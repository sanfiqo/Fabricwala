using System.Globalization;
using System.Text;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using TextileConnect.Application.Businesses;
using TextileConnect.Application.Catalogue;
using TextileConnect.Application.Common;
using TextileConnect.Infrastructure.Persistence;

namespace TextileConnect.Api;

/// <summary>
/// Bulk product import under <c>/api/v1/seller/products/bulk</c> (P16.1 / P10.19, spec docs/ui-v3/28 part A):
/// <c>GET /template</c>, <c>POST /preview</c> (the review step; <c>format=csv</c> gives the error report), <c>POST /import</c> (publishes the ready rows and skips the rest)
/// and <c>GET /imports</c> (the import log). Both POSTs take a multipart <c>file</c> and <c>updateExisting</c> (default false): a SKU the seller already has then updates that product.
/// New products are always drafts: photos are added after the import. Files are checked in the request (2 MB, 2,000 rows), not in a background job.
/// </summary>
public static class ProductImportEndpoints
{
    public const string AuditAction = "products.import";

    public static void Map(RouteGroupBuilder group)
    {
        group.MapGet("/template", () => Results.File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(ProductImportCsv.Template + "\r\n")).ToArray(), "text/csv; charset=utf-8", "product-import-template.csv"));

        group.MapPost("/preview", async (IFormFile file, bool? updateExisting, string? format, ICurrentBusiness current, MarketplaceDbContext db, CancellationToken ct) =>
        {
            if (format is not (null or "json" or "csv")) return Results.BadRequest();
            var bytes = await ReadAsync(file, ct);
            var preview = ProductImportCsv.Check(bytes, await ContextAsync(db, current.RequireBusinessId(), bytes, ct), updateExisting == true);
            return format == "csv" ? Results.File(ErrorReport(preview.Errors), "text/csv; charset=utf-8", "import-errors.csv") : Results.Ok(preview);
        }).RequireRateLimiting(ApiRateLimiting.ImportPolicy);

        group.MapPost("/import", async (IFormFile file, bool? updateExisting, ICurrentBusiness current, MarketplaceDbContext db, ISellerProductService products, IAuditTrail audit, CancellationToken ct) =>
        {
            var sellerId = current.RequireBusinessId();
            var bytes = await ReadAsync(file, ct);
            var preview = ProductImportCsv.Check(bytes, await ContextAsync(db, sellerId, bytes, ct), updateExisting == true);
            var errors = preview.Errors.ToList();
            var outcomes = new List<ProductImportOutcome>();
            foreach (var row in preview.Items)
            {
                try
                {
                    if (row.ExistingProductId is { } id)
                    {
                        var current1 = await products.GetAsync(sellerId, id, ct);
                        var updated = current1 is null ? null : await products.UpdateAsync(sellerId, id, UpdateRequest(row, current1), ct);
                        if (updated is null) { errors.Add(new(row.Row, row.Sku, "sku", "The product with this SKU was removed.")); outcomes.Add(new(row.Row, row.Sku, null, "skipped")); }
                        else outcomes.Add(new(row.Row, row.Sku, updated.Id, "updated"));
                    }
                    else outcomes.Add(new(row.Row, row.Sku, (await products.CreateAsync(sellerId, CreateRequest(row), ct)).Id, "created"));
                }
                catch (Exception exception) when (exception is ValidationException or RuleViolationException)
                {
                    db.ChangeTracker.Clear(); // nothing half-made of this row may be saved with the next one
                    var fields = exception is ValidationException validation ? string.Join(", ", validation.Errors.Select(x => x.PropertyName).Distinct()) : exception.Message;
                    errors.Add(new(row.Row, row.Sku, "row", "Could not be saved: " + fields));
                    outcomes.Add(new(row.Row, row.Sku, null, "skipped"));
                }
            }
            var name = FileName(file.FileName);
            var added = outcomes.Count(x => x.Action == "created"); var changed = outcomes.Count(x => x.Action == "updated");
            var skipped = preview.Rows - added - changed;
            audit.Record(AuditAction, "Business", sellerId, string.Create(CultureInfo.InvariantCulture, $"rows={preview.Rows};added={added};updated={changed};skipped={skipped};file={name}"));
            await db.SaveChangesAsync(ct);
            return Results.Ok(new ProductImportResult(name, preview.Rows, added, changed, skipped, outcomes, errors.OrderBy(x => x.Row).ToList()));
        }).RequireRateLimiting(ApiRateLimiting.ImportPolicy);

        group.MapGet("/imports", async (ICurrentBusiness current, MarketplaceDbContext db, CancellationToken ct) =>
        {
            var key = current.RequireBusinessId().ToString(CultureInfo.InvariantCulture);
            var rows = await db.AuditLogs.AsNoTracking().Where(x => x.Action == AuditAction && x.EntityName == "Business" && x.EntityId == key)
                .OrderByDescending(x => x.Id).Take(50).Select(x => new { x.CreatedAtUtc, x.Details }).ToListAsync(ct);
            return Results.Ok(rows.Select(x => LogEntry(x.CreatedAtUtc, x.Details)).ToList());
        });
    }

    private static async Task<byte[]> ReadAsync(IFormFile file, CancellationToken ct)
    {
        if (file.Length > ProductImportCsv.MaxBytes) throw new RuleViolationException("import_file_invalid", "The file is larger than 2 MB. Split it into smaller files.", 400);
        if (!file.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) throw new RuleViolationException("import_file_invalid", "Upload a .csv file. In Excel use Save As, CSV UTF-8.", 400);
        using var memory = new MemoryStream();
        await file.CopyToAsync(memory, ct);
        return memory.ToArray();
    }

    /// <summary>Categories by id, slug or name (a name used by two categories must be given by slug), the seller's SKUs and the SKUs of the file that other sellers use.</summary>
    private static async Task<ProductImportCsv.Context> ContextAsync(MarketplaceDbContext db, long sellerId, byte[] bytes, CancellationToken ct)
    {
        var (header, rows) = ProductImportCsv.Read(bytes);
        var skuColumn = Array.IndexOf(header, "sku");
        var fileSkus = rows.Where(r => r.Cells.Length == header.Length).Select(r => r.Cells[skuColumn].Trim()).Where(x => x.Length > 0).Distinct().ToList();
        var categories = await db.Categories.AsNoTracking().Where(x => x.IsActive).Select(x => new { x.Id, x.Slug, x.Name }).ToListAsync(ct);
        var matches = await db.ProductVariants.AsNoTracking().Where(v => fileSkus.Contains(v.Sku))
            .Join(db.Products, v => v.ProductId, p => p.Id, (v, p) => new { v.Sku, p.Id, p.SellerBusinessId, p.IsDeleted }).ToListAsync(ct);
        var mine = matches.Where(x => x.SellerBusinessId == sellerId && !x.IsDeleted).GroupBy(x => x.Sku, StringComparer.OrdinalIgnoreCase).ToDictionary(x => x.Key, x => x.First().Id, StringComparer.OrdinalIgnoreCase);
        var taken = matches.Where(x => !mine.ContainsKey(x.Sku)).Select(x => x.Sku).ToHashSet(StringComparer.OrdinalIgnoreCase);
        long? Find(string text)
        {
            if (long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var id)) return categories.Any(x => x.Id == id) ? id : null;
            var bySlug = categories.FirstOrDefault(x => string.Equals(x.Slug, text, StringComparison.OrdinalIgnoreCase));
            if (bySlug is not null) return bySlug.Id;
            var byName = categories.Where(x => string.Equals(x.Name, text, StringComparison.OrdinalIgnoreCase)).ToList();
            return byName.Count == 1 ? byName[0].Id : null;
        }
        return new(Find, mine, taken.Contains);
    }

    private static SellerProductRequest CreateRequest(ProductImportRow row) => new(row.Name, row.CategoryId, row.Description, row.Material, row.FabricSpec, null, row.HsnCode,
        0, 0, null, row.GstRate, row.Moq, row.Unit, [new SellerVariantInput(null, row.Sku, null, null, row.Stock ?? 0)], row.Tiers, false);

    /// <summary>The file sets name, category, unit, MOQ, prices and GST; an empty optional cell keeps what the product has. Other variants and fields stay as they are.</summary>
    private static SellerProductRequest UpdateRequest(ProductImportRow row, SellerProductDetail current) => new(row.Name, row.CategoryId, row.Description ?? current.Description,
        row.Material ?? current.Material, row.FabricSpec ?? current.FabricSpec, current.Season, row.HsnCode ?? current.HsnCode, current.WeightPerUnitGrams, current.DispatchDays,
        current.ReturnPolicy, row.GstRate, row.Moq, row.Unit,
        current.Variants.Select(v => new SellerVariantInput(v.Id, v.Sku, v.Size, v.Colour,
            row.Stock is { } stock && string.Equals(v.Sku, row.Sku, StringComparison.OrdinalIgnoreCase) ? stock : v.StockQty, v.IsActive)).ToList(), row.Tiers, false);

    private static byte[] ErrorReport(IEnumerable<ProductImportError> errors)
    {
        var text = new StringBuilder("row,sku,field,message\r\n");
        foreach (var e in errors) text.Append(e.Row.ToString(CultureInfo.InvariantCulture)).Append(',').Append(CsvCell.Text(e.Sku)).Append(',').Append(e.Field).Append(',').Append(CsvCell.Text(e.Message)).Append("\r\n");
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(text.ToString())).ToArray();
    }

    /// <summary>The file name for the log: no folders, no separators of the stored note, at most 100 characters.</summary>
    private static string FileName(string? name)
    {
        var clean = new string(Path.GetFileName(name ?? string.Empty).Where(c => !char.IsControl(c) && c is not ';' and not '=').ToArray()).Trim();
        return clean.Length == 0 ? "import.csv" : clean.Length > 100 ? clean[..100] : clean;
    }

    private static ProductImportLogEntry LogEntry(DateTime at, string? details)
    {
        var parts = (details ?? string.Empty).Split(';', 5).Select(x => x.Split('=', 2)).Where(x => x.Length == 2).ToDictionary(x => x[0], x => x[1]);
        int Count(string key) => parts.TryGetValue(key, out var v) && int.TryParse(v, CultureInfo.InvariantCulture, out var n) ? n : 0;
        var skipped = Count("skipped");
        return new(at, parts.GetValueOrDefault("file") ?? "import.csv", Count("rows"), Count("added"), Count("updated"), skipped, skipped == 0 ? "Done" : "DoneWithSkippedRows");
    }
}
