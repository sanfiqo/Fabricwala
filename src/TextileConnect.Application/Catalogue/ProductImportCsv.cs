using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using TextileConnect.Application.Common;
using TextileConnect.Domain.Catalogue;

namespace TextileConnect.Application.Catalogue;

/// <summary>
/// Bulk product import from CSV (spec docs/ui-v3/28 part A, FM-601). The file is UTF-8 text of at most 2 MB and 2,000 data rows, columns in any order (names are not case-sensitive).
/// A file that breaks a file rule (not text, too big, a required or unknown column) is rejected whole with <see cref="RuleViolationException"/>; otherwise every row is checked on
/// its own and a row with a problem is reported and skipped. All checks run on the server; the browser check is only for quick feedback.
/// </summary>
public static partial class ProductImportCsv
{
    public const long MaxBytes = 2 * 1024 * 1024;
    public const int MaxRows = 2000;
    public const int MaxTiers = 10;

    /// <summary>The spec's required columns plus gst_rate: GST decides the tax invoice, so it is never guessed.</summary>
    public static readonly string[] RequiredColumns = ["sku", "name", "category", "unit", "price_min", "price_max", "moq", "gst_rate"];
    public static readonly string[] OptionalColumns = ["width_in", "gsm", "composition", "tier_prices", "hsn_code", "stock", "description"];
    public static string Template => string.Join(",", RequiredColumns.Take(7).Concat(["width_in", "gsm", "composition", "tier_prices", "gst_rate", "hsn_code", "stock", "description"]));

    [GeneratedRegex("^[A-Za-z0-9._-]{1,64}$")]
    private static partial Regex SkuPattern();

    [GeneratedRegex("^[0-9]{4,8}$")]
    private static partial Regex HsnPattern();

    /// <summary>What the parser needs to know about the seller and the catalogue.</summary>
    /// <param name="FindCategory">Active category id for an id, slug or name, or null.</param>
    /// <param name="MySkus">The seller's own SKUs (any case) and the product each belongs to.</param>
    /// <param name="SkuTakenElsewhere">True when another seller already uses the SKU (SKUs are unique across the platform).</param>
    public sealed record Context(Func<string, long?> FindCategory, IReadOnlyDictionary<string, long> MySkus, Func<string, bool> SkuTakenElsewhere);

    /// <summary>Reads the bytes into a header and data rows (blank lines left out). Each row keeps its line number.</summary>
    public static (string[] Header, List<(int Line, string[] Cells)> Rows) Read(byte[] bytes)
    {
        if (bytes.Length == 0) throw FileError("The file is empty.");
        if (bytes.Length > MaxBytes) throw FileError("The file is larger than 2 MB. Split it into smaller files.");
        string text;
        try { text = new UTF8Encoding(false, true).GetString(bytes); }
        catch (DecoderFallbackException) { throw FileError("The file is not UTF-8 text. In Excel use Save As, CSV UTF-8."); }
        if (text.Length > 0 && text[0] == '﻿') text = text[1..];
        if (text.Contains('\0')) throw FileError("The file is not a text file.");

        var records = Split(text);
        if (records.Count == 0) throw FileError("The file is empty.");
        var header = records[0].Cells.Select(x => x.Trim().ToLowerInvariant()).ToArray();
        var known = RequiredColumns.Concat(OptionalColumns).ToHashSet();
        var unknown = header.Where(x => !known.Contains(x)).ToList();
        if (unknown.Count > 0) throw FileError("Unknown column: " + string.Join(", ", unknown) + ". Use the template.");
        if (header.Distinct().Count() != header.Length) throw FileError("A column appears twice.");
        var missing = RequiredColumns.Where(x => !header.Contains(x)).ToList();
        if (missing.Count > 0) throw FileError("Missing required column: " + string.Join(", ", missing) + ".");
        var rows = records.Skip(1).Where(r => r.Cells.Any(c => !string.IsNullOrWhiteSpace(c))).ToList();
        if (rows.Count == 0) throw FileError("The file has no product rows.");
        if (rows.Count > MaxRows) throw FileError($"The file has more than {MaxRows} product rows. Split it into smaller files.");
        return (header, rows);
    }

    /// <summary>Checks every row. With updateExisting false a row whose SKU is already one of the seller's products is reported, not updated.</summary>
    public static ProductImportPreview Check(byte[] bytes, Context context, bool updateExisting)
    {
        var (header, rows) = Read(bytes);
        var errors = new List<ProductImportError>();
        var ready = new List<ProductImportRow>();
        var seenSkus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var updatedProducts = new HashSet<long>();
        foreach (var (line, cells) in rows)
        {
            var rowErrors = new List<ProductImportError>();
            if (cells.Length != header.Length)
            {
                errors.Add(new(line, null, "row", $"Expected {header.Length} values, found {cells.Length}. Put a value with a comma in quotes."));
                continue;
            }
            var values = header.Select((name, i) => (name, value: cells[i].Trim())).ToDictionary(x => x.name, x => x.value);
            string Get(string name) => values.TryGetValue(name, out var value) ? value : string.Empty;
            var sku = Get("sku");
            void Fail(string field, string message) => rowErrors.Add(new(line, sku.Length == 0 ? null : sku, field, message));

            if (sku.Length == 0) Fail("sku", "SKU is required.");
            else if (!SkuPattern().IsMatch(sku)) Fail("sku", "SKU may use only letters, digits, dot, dash and underscore (up to 64).");
            else if (!seenSkus.Add(sku)) Fail("sku", "This SKU is already used on another row of the file.");
            long? existing = sku.Length > 0 && context.MySkus.TryGetValue(sku, out var productId) ? productId : null;
            if (existing is null && sku.Length > 0 && SkuPattern().IsMatch(sku) && context.SkuTakenElsewhere(sku)) Fail("sku", "This SKU is already used on FabricWala. Choose another.");
            if (existing is not null && !updateExisting) Fail("sku", "A product with this SKU exists. Choose \"Update existing products\" to change it.");
            if (existing is { } id && updateExisting && !updatedProducts.Add(id)) Fail("sku", "Another row already updates the product that has this SKU.");

            var name = Get("name");
            if (name.Length == 0) Fail("name", "Name is required.");
            else if (name.Length > 200) Fail("name", "Name is longer than 200 characters.");

            var categoryId = Get("category") is { Length: > 0 } category ? context.FindCategory(category) : null;
            if (categoryId is null) Fail("category", "Unknown category. Use a category name or slug from FabricWala.");

            ProductUnit? unit = Get("unit").ToLowerInvariant() switch { "metre" => ProductUnit.Metre, "kg" => ProductUnit.Kg, "piece" => ProductUnit.Piece, _ => null };
            if (unit is null) Fail("unit", "Unit must be metre, kg or piece.");

            var priceMin = Money(Get("price_min"));
            var priceMax = Money(Get("price_max"));
            if (priceMin is null) Fail("price_min", "Enter a price above 0 with at most 2 decimals.");
            if (priceMax is null) Fail("price_max", "Enter a price above 0 with at most 2 decimals.");
            if (priceMin is not null && priceMax is not null && priceMax < priceMin) Fail("price_max", "price_max must not be lower than price_min.");

            int? moq = int.TryParse(Get("moq"), NumberStyles.None, CultureInfo.InvariantCulture, out var m) && m is >= 1 and <= 1_000_000 ? m : null;
            if (moq is null) Fail("moq", "MOQ must be a whole number above 0.");

            decimal? gst = Number(Get("gst_rate")) is { } g && g is >= 0 and <= 28 ? g : null;
            if (gst is null) Fail("gst_rate", "Enter the GST rate in percent, for example 5.");

            var hsn = Optional(Get("hsn_code"));
            if (hsn is not null && !HsnPattern().IsMatch(hsn)) Fail("hsn_code", "HSN code must be 4 to 8 digits.");

            int? stock = null;
            if (Optional(Get("stock")) is { } stockText)
            {
                if (int.TryParse(stockText, NumberStyles.None, CultureInfo.InvariantCulture, out var s) && s <= 10_000_000) stock = s;
                else Fail("stock", "Stock must be a whole number, 0 or more.");
            }

            decimal? width = null, gsm = null;
            if (Optional(Get("width_in")) is { } widthText && (width = Number(widthText)) is not (> 0 and <= 500)) Fail("width_in", "Width must be a number of inches.");
            if (Optional(Get("gsm")) is { } gsmText && (gsm = Number(gsmText)) is not (> 0 and <= 5000)) Fail("gsm", "GSM must be a number.");
            var composition = Optional(Get("composition"));
            if (composition?.Length > 100) Fail("composition", "Composition is longer than 100 characters.");
            var description = Optional(Get("description"));
            if (description?.Length > 4000) Fail("description", "Description is longer than 4,000 characters.");

            var tiers = new List<SellerTierInput>();
            if (Optional(Get("tier_prices")) is { } tierText)
            {
                var parts = tierText.Split('|');
                if (parts.Length > MaxTiers) Fail("tier_prices", $"Use at most {MaxTiers} tiers.");
                foreach (var part in parts.Take(MaxTiers))
                {
                    var pair = part.Split(':');
                    if (pair.Length == 2 && int.TryParse(pair[0].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var qty) && qty is >= 1 and <= 1_000_000 && Money(pair[1].Trim()) is { } price)
                        tiers.Add(new(qty, price));
                    else { Fail("tier_prices", "Write tiers as quantity:price separated by |, for example 20:620|100:590."); tiers.Clear(); break; }
                }
                for (var i = 1; i < tiers.Count; i++)
                {
                    if (tiers[i].MinQty <= tiers[i - 1].MinQty) { Fail("tier_prices", "Tier quantities must go up."); break; }
                    if (tiers[i].PricePerUnit > tiers[i - 1].PricePerUnit) { Fail("tier_prices", "Tier prices must not go up as the quantity goes up."); break; }
                }
                if (tiers.Count > 0 && moq is not null && tiers[0].MinQty != moq) Fail("tier_prices", "The first tier must start at the MOQ.");
                if (tiers.Count > 0 && priceMax is not null && priceMin is not null && (tiers[0].PricePerUnit != priceMax || tiers[^1].PricePerUnit != priceMin))
                    Fail("tier_prices", "price_max must be the first tier price and price_min the last tier price.");
            }
            else if (priceMin is not null && priceMax is not null && moq is not null)
            {
                if (priceMin != priceMax) Fail("tier_prices", "Add tier_prices when price_min and price_max differ.");
                else tiers.Add(new(moq.Value, priceMax.Value));
            }

            if (rowErrors.Count > 0) { errors.AddRange(rowErrors); continue; }
            var spec = string.Join(", ", new[] { width is { } w ? $"{w.ToString("0.##", CultureInfo.InvariantCulture)} in wide" : null, gsm is { } x ? $"{x.ToString("0.##", CultureInfo.InvariantCulture)} GSM" : null }.Where(v => v is not null));
            ready.Add(new(line, sku, name, categoryId!.Value, unit!.Value, moq!.Value, tiers, gst!.Value, hsn, composition, spec.Length == 0 ? null : spec, description, stock, existing));
        }
        var badRows = errors.Select(x => x.Row).Distinct().Count();
        return new(rows.Count, ready.Count, badRows, ready.Count(x => x.ExistingProductId is not null), ready, errors);
    }

    private static RuleViolationException FileError(string message) => new("import_file_invalid", message, 400);

    private static string? Optional(string value) => value.Length == 0 ? null : value;

    private static decimal? Number(string value) =>
        decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) ? number : null;

    private static decimal? Money(string value) =>
        Number(value) is { } number && number is > 0 and <= 10_000_000 && decimal.Round(number, 2) == number ? number : null;

    /// <summary>RFC 4180: values may be in double quotes, a quote inside is doubled, and a quoted value may hold commas and line breaks.</summary>
    private static List<(int Line, string[] Cells)> Split(string text)
    {
        var records = new List<(int, string[])>();
        var cells = new List<string>();
        var cell = new StringBuilder();
        var quoted = false; var line = 1; var start = 1;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else { if (c == '\n') line++; cell.Append(c); }
                continue;
            }
            switch (c)
            {
                case '"' when cell.Length == 0: quoted = true; break;
                case ',': cells.Add(cell.ToString()); cell.Clear(); break;
                case '\r': break;
                case '\n':
                    cells.Add(cell.ToString()); cell.Clear(); records.Add((start, cells.ToArray())); cells.Clear();
                    line++; start = line; break;
                default: cell.Append(c); break;
            }
        }
        if (quoted) throw FileError($"A quote opened on line {start} is never closed.");
        if (cell.Length > 0 || cells.Count > 0) { cells.Add(cell.ToString()); records.Add((start, cells.ToArray())); }
        return records;
    }
}
