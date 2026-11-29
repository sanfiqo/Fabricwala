using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TextileConnect.Api;
using TextileConnect.Infrastructure.Persistence;

namespace TextileConnect.Tests;

public sealed class DataExportHttpTests
{
    private static async Task<string[]> LinesAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes.Take(3)); // Excel reads it as UTF-8
        return System.Text.Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
    }

    [Fact]
    public async Task Product_export_has_only_my_live_products_one_line_per_variant_and_guards_formulasAsync()
    {
        await using var fixture = await PaymentHttpTests.StartAsync(app => app.MapDataExportEndpoints());
        using (var scope = fixture.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MarketplaceDbContext>();
            var mine = await db.Products.Where(p => p.SellerBusinessId == 10).OrderBy(p => p.Id).ToListAsync();
            mine[0].Title = "=HYPERLINK(\"http://evil\",\"x\")";
            if (mine.Count > 1) mine[1].IsDeleted = true;
            await db.SaveChangesAsync();
        }
        using var seller = await fixture.ClientAsync("Manufacturer", "seller-user", 10);
        var lines = await LinesAsync(await seller.GetAsync("/api/v1/seller/exports/products"));
        Assert.StartsWith("ProductId,Title,Category,Status", lines[0]);

        using var scope2 = fixture.Services.CreateScope();
        var db2 = scope2.ServiceProvider.GetRequiredService<MarketplaceDbContext>();
        var live = await db2.Products.Where(p => p.SellerBusinessId == 10 && !p.IsDeleted).Select(p => p.Id).ToListAsync();
        var expected = 0;
        foreach (var id in live) expected += Math.Max(1, await db2.ProductVariants.CountAsync(v => v.ProductId == id));
        Assert.Equal(expected, lines.Length - 1);
        Assert.Contains(lines, l => l.Contains("\"'=HYPERLINK(\"\"http://evil\"\",\"\"x\"\")\""));
        var otherIds = await db2.Products.Where(p => p.SellerBusinessId != 10 || p.IsDeleted).Select(p => p.Id.ToString()).ToListAsync();
        Assert.DoesNotContain(lines.Skip(1), l => otherIds.Contains(l.Split(',')[0]));

        using var retailer = await fixture.ClientAsync("Retailer", "retailer-user", 30);
        Assert.Equal(HttpStatusCode.Forbidden, (await retailer.GetAsync("/api/v1/seller/exports/products")).StatusCode);
        using var anonymous = await fixture.ClientAsync(null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/seller/exports/products")).StatusCode);
    }

    [Fact]
    public async Task Order_exports_show_each_side_only_its_own_orders_for_the_periodAsync()
    {
        await using var fixture = await PaymentHttpTests.StartAsync(app => app.MapDataExportEndpoints());
        using var retailer = await fixture.ClientAsync("Retailer", "retailer-user", 30);
        using var seller = await fixture.ClientAsync("Manufacturer", "seller-user", 10);
        using var other = await fixture.ClientAsync("Manufacturer", "other-seller", 12);
        await SellerOrderHttpTests.PlaceAsync(retailer);
        string number;
        using (var scope = fixture.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MarketplaceDbContext>();
            var order = await db.Orders.Where(o => o.RetailerBusinessId == 30).OrderByDescending(o => o.Id).FirstAsync();
            number = order.OrderNumber;
            (await db.OrderItems.FirstAsync(i => i.SellerOrder!.OrderId == order.Id)).Colour = "+cmd|' /C calc'!A0";
            await db.SaveChangesAsync();
        }

        var sellerLines = await LinesAsync(await seller.GetAsync("/api/v1/seller/exports/orders"));
        Assert.StartsWith("OrderNumber,PlacedAt,Status,PaymentStatus,Retailer", sellerLines[0]);
        var line = Assert.Single(sellerLines, l => l.StartsWith(number + ","));
        Assert.Contains(",'+cmd|' /C calc'!A0,", line);
        Assert.Contains(",60,", line); // quantity
        Assert.Contains(",480.00,", line); // unit price from the slab
        Assert.Contains(",28800.00,", line); // line value

        var retailerLines = await LinesAsync(await retailer.GetAsync("/api/v1/orders/export"));
        Assert.StartsWith("OrderNumber,PlacedAt,Status,PaymentStatus,Seller", retailerLines[0]);
        Assert.Contains(retailerLines, l => l.StartsWith(number + ","));

        Assert.Single(await LinesAsync(await other.GetAsync("/api/v1/seller/exports/orders"))); // header only
        Assert.Single(await LinesAsync(await seller.GetAsync("/api/v1/seller/exports/orders?from=2020-01-01&to=2020-01-31")));
        Assert.Equal(HttpStatusCode.BadRequest, (await seller.GetAsync("/api/v1/seller/exports/orders?from=2020-01-01&to=2021-06-01")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await retailer.GetAsync("/api/v1/orders/export?from=01-01-2020")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await retailer.GetAsync("/api/v1/seller/exports/orders")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await seller.GetAsync("/api/v1/orders/export")).StatusCode);
    }
}
