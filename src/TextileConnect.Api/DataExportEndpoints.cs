using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using TextileConnect.Application.Businesses;
using TextileConnect.Application.Common;
using TextileConnect.Infrastructure.Persistence;

namespace TextileConnect.Api;

/// <summary>
/// CSV exports of the signed-in business's own data (P16.2, FM-602), beside the payout and invoice register exports:
/// <c>GET /api/v1/seller/exports/products</c> (one line per variant, deleted products left out), <c>GET /api/v1/seller/exports/orders</c> and
/// <c>GET /api/v1/orders/export</c> for a retailer (one line per order line). Orders take <c>from</c> and <c>to</c> as yyyy-MM-dd, India time
/// (default this month so far, at most 366 days). Every typed text goes through <see cref="CsvCell"/>. No phone numbers or other people's personal data.
/// </summary>
public static class DataExportEndpoints
{
    internal const int MaxRows = 20_000;
    private static readonly TimeSpan India = TimeSpan.FromMinutes(330);

    public static void MapDataExportEndpoints(this WebApplication app)
    {
        app.MapGet("/api/v1/seller/exports/products", async (ICurrentBusiness current, MarketplaceDbContext db, CancellationToken ct) =>
        {
            var sellerId = current.RequireBusinessId();
            var rows = await (from p in db.Products.AsNoTracking().Where(p => p.SellerBusinessId == sellerId && !p.IsDeleted)
                              join c in db.Categories on p.CategoryId equals c.Id
                              from v in db.ProductVariants.Where(v => v.ProductId == p.Id).DefaultIfEmpty()
                              orderby p.Id, v!.Id
                              select new { p.Id, p.Title, Category = c.Name, p.Status, p.Moq, p.Unit, p.GstRate, p.HsnCode, p.PriceFrom, p.PriceTo, p.DispatchDays, p.UpdatedAtUtc,
                                  Sku = (string?)v!.Sku, Size = (string?)v.Size, Colour = (string?)v.Colour, Stock = (int?)v.StockQty, Active = (bool?)v.IsActive })
                .Take(MaxRows + 1).ToListAsync(ct);
            TooLarge(rows.Count, "products");
            var text = new StringBuilder("ProductId,Title,Category,Status,Moq,Unit,GstRate,HsnCode,PriceFrom,PriceTo,DispatchDays,Sku,Size,Colour,Stock,VariantActive,UpdatedAt\r\n");
            foreach (var r in rows)
                Line(text, r.Id.ToString(CultureInfo.InvariantCulture), CsvCell.Text(r.Title), CsvCell.Text(r.Category), r.Status.ToString(), r.Moq.ToString(CultureInfo.InvariantCulture),
                    r.Unit.ToString(), Number(r.GstRate), CsvCell.Text(r.HsnCode), Money(r.PriceFrom), Money(r.PriceTo), r.DispatchDays.ToString(CultureInfo.InvariantCulture),
                    CsvCell.Text(r.Sku), CsvCell.Text(r.Size), CsvCell.Text(r.Colour), r.Stock?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                    r.Active is null ? string.Empty : r.Active.Value ? "yes" : "no", r.UpdatedAtUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            return File(text, "products.csv");
        }).RequireAuthorization("ApprovedBusiness").RequireAuthorization(p => p.RequireRole("Manufacturer"));

        app.MapGet("/api/v1/seller/exports/orders", async (string? from, string? to, ICurrentBusiness current, MarketplaceDbContext db, CancellationToken ct) =>
        {
            if (!InvoiceRegisterEndpoints.TryRange(from, to, out var start, out var end)) return Results.BadRequest();
            var sellerId = current.RequireBusinessId();
            var (after, before) = Utc(start, end);
            var rows = await (from i in db.OrderItems.AsNoTracking()
                              join so in db.SellerOrders on i.SellerOrderId equals so.Id
                              join o in db.Orders on so.OrderId equals o.Id
                              join b in db.Businesses on o.RetailerBusinessId equals b.Id
                              where so.ManufacturerBusinessId == sellerId && so.PlacedAtUtc >= after && so.PlacedAtUtc < before
                              orderby so.PlacedAtUtc, so.Id, i.Id
                              select new { o.OrderNumber, so.PlacedAtUtc, so.Status, o.PaymentStatus, Retailer = b.DisplayName, o.DeliveryCity, o.DeliveryPincode,
                                  i.Title, i.Size, i.Colour, i.HsnCode, i.Quantity, i.UnitPrice, i.GstRate, i.GstAmount, so.Total })
                .Take(MaxRows + 1).ToListAsync(ct);
            TooLarge(rows.Count, "order lines");
            var text = new StringBuilder("OrderNumber,PlacedAt,Status,PaymentStatus,Retailer,DeliveryCity,DeliveryPincode,Product,Size,Colour,HsnCode,Quantity,UnitPrice,GstRate,GstAmount,LineValue,OrderTotal\r\n");
            foreach (var r in rows)
                Line(text, CsvCell.Text(r.OrderNumber), Date(r.PlacedAtUtc), r.Status, r.PaymentStatus, CsvCell.Text(r.Retailer), CsvCell.Text(r.DeliveryCity), CsvCell.Text(r.DeliveryPincode),
                    CsvCell.Text(r.Title), CsvCell.Text(r.Size), CsvCell.Text(r.Colour), CsvCell.Text(r.HsnCode), r.Quantity.ToString(CultureInfo.InvariantCulture), Money(r.UnitPrice),
                    Number(r.GstRate), Money(r.GstAmount), Money(r.UnitPrice * r.Quantity), Money(r.Total));
            return File(text, $"orders-{start:yyyyMMdd}-{end:yyyyMMdd}.csv");
        }).RequireAuthorization("ApprovedBusiness").RequireAuthorization(p => p.RequireRole("Manufacturer"));

        app.MapGet("/api/v1/orders/export", async (string? from, string? to, ICurrentBusiness current, MarketplaceDbContext db, CancellationToken ct) =>
        {
            if (!InvoiceRegisterEndpoints.TryRange(from, to, out var start, out var end)) return Results.BadRequest();
            var retailerId = current.RequireBusinessId();
            var (after, before) = Utc(start, end);
            var rows = await (from i in db.OrderItems.AsNoTracking()
                              join so in db.SellerOrders on i.SellerOrderId equals so.Id
                              join o in db.Orders on so.OrderId equals o.Id
                              join b in db.Businesses on so.ManufacturerBusinessId equals b.Id
                              where o.RetailerBusinessId == retailerId && o.PlacedAtUtc >= after && o.PlacedAtUtc < before
                              orderby o.PlacedAtUtc, so.Id, i.Id
                              select new { o.OrderNumber, o.PlacedAtUtc, so.Status, o.PaymentStatus, Seller = b.DisplayName,
                                  i.Title, i.Size, i.Colour, i.HsnCode, i.Quantity, i.UnitPrice, i.GstRate, i.GstAmount, so.Total })
                .Take(MaxRows + 1).ToListAsync(ct);
            TooLarge(rows.Count, "order lines");
            var text = new StringBuilder("OrderNumber,PlacedAt,Status,PaymentStatus,Seller,Product,Size,Colour,HsnCode,Quantity,UnitPrice,GstRate,GstAmount,LineValue,SellerOrderTotal\r\n");
            foreach (var r in rows)
                Line(text, CsvCell.Text(r.OrderNumber), Date(r.PlacedAtUtc), r.Status, r.PaymentStatus, CsvCell.Text(r.Seller), CsvCell.Text(r.Title), CsvCell.Text(r.Size),
                    CsvCell.Text(r.Colour), CsvCell.Text(r.HsnCode), r.Quantity.ToString(CultureInfo.InvariantCulture), Money(r.UnitPrice), Number(r.GstRate), Money(r.GstAmount),
                    Money(r.UnitPrice * r.Quantity), Money(r.Total));
            return File(text, $"my-orders-{start:yyyyMMdd}-{end:yyyyMMdd}.csv");
        }).RequireAuthorization("ApprovedBusiness").RequireAuthorization(p => p.RequireRole("Retailer"));
    }

    /// <summary>India dates to a UTC window: from the start of <paramref name="start"/> to the end of <paramref name="end"/>.</summary>
    private static (DateTime After, DateTime Before) Utc(DateOnly start, DateOnly end) =>
        (start.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc) - India, end.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc) - India);

    private static void TooLarge(int count, string what)
    {
        if (count > MaxRows) throw new RuleViolationException("export_too_large", $"There are more than {MaxRows} {what} to export. Choose a shorter period.", 400);
    }

    private static void Line(StringBuilder text, params string[] cells) => text.Append(string.Join(',', cells)).Append("\r\n");
    private static string Date(DateTime utc) => (utc + India).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
    private static string Money(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);
    private static string Money(decimal? value) => value is { } v ? Money(v) : string.Empty;
    private static string Number(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>The first bytes tell Excel that the file is UTF-8 (Hindi titles and the rupee sign stay readable).</summary>
    private static IResult File(StringBuilder text, string name) =>
        Results.File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(text.ToString())).ToArray(), "text/csv; charset=utf-8", name);
}
