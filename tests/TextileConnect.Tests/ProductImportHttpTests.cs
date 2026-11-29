using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TextileConnect.Api;
using TextileConnect.Domain.Catalogue;
using TextileConnect.Infrastructure.Persistence;

namespace TextileConnect.Tests;

public sealed class ProductImportHttpTests
{
    private const string Header = "sku,name,category,unit,price_min,price_max,moq,gst_rate,tier_prices,stock";

    private static MultipartFormDataContent File(string text, string name = "products.csv") =>
        new() { { new ByteArrayContent(Encoding.UTF8.GetBytes(text)), "file", name } };

    private static async Task<(MarketplaceHttpFixture Fixture, string Category)> StartAsync()
    {
        var fixture = await PaymentHttpTests.StartAsync(app => app.MapBulkProductEndpoints());
        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MarketplaceDbContext>();
        return (fixture, (await db.Products.Where(p => p.Id == 1).Join(db.Categories, p => p.CategoryId, c => c.Id, (p, c) => c.Slug).SingleAsync()));
    }

    [Fact]
    public async Task Import_creates_drafts_skips_bad_rows_and_writes_the_import_logAsync()
    {
        var (fixture, category) = await StartAsync();
        await using var _ = fixture;
        using var seller = await fixture.ClientAsync("Manufacturer", "seller-user", 10);
        var csv = $"{Header}\nNEW-1,\"Poplin, 40s\",{category},metre,560,620,20,5,20:620|100:590|500:560,300\nNEW-2,Twill,{category},yard,300,300,50,5,,\nKURTI-M,Copy,{category},kg,100,100,10,5,,";

        var preview = await PaymentHttpTests.JsonAsync(await seller.PostAsync("/api/v1/seller/products/bulk/preview", File(csv)));
        Assert.Equal((3, 1, 2), (preview.GetProperty("rows").GetInt32(), preview.GetProperty("ready").GetInt32(), preview.GetProperty("needFixing").GetInt32()));
        using (var scope = fixture.Services.CreateScope())
            Assert.False(await scope.ServiceProvider.GetRequiredService<MarketplaceDbContext>().ProductVariants.AnyAsync(v => v.Sku == "NEW-1")); // preview saves nothing

        var result = await PaymentHttpTests.JsonAsync(await seller.PostAsync("/api/v1/seller/products/bulk/import", File(csv)));
        Assert.Equal((1, 0, 2), (result.GetProperty("added").GetInt32(), result.GetProperty("updated").GetInt32(), result.GetProperty("skipped").GetInt32()));
        Assert.Equal(["unit", "sku"], result.GetProperty("errors").EnumerateArray().Select(x => x.GetProperty("field").GetString()));
        using (var scope = fixture.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MarketplaceDbContext>();
            var variant = await db.ProductVariants.SingleAsync(v => v.Sku == "NEW-1");
            var product = await db.Products.SingleAsync(p => p.Id == variant.ProductId);
            Assert.Equal((10L, "Poplin, 40s", ProductStatus.Draft, ProductUnit.Metre, 20, 300), (product.SellerBusinessId, product.Title, product.Status, product.Unit, product.Moq, variant.StockQty));
            Assert.Equal((560m, 620m), (product.PriceFrom, product.PriceTo));
            Assert.Equal([20, 100, 500], await db.PriceSlabs.Where(s => s.ProductId == product.Id).OrderBy(s => s.MinQty).Select(s => s.MinQty).ToListAsync());
            var audit = await db.AuditLogs.SingleAsync(a => a.Action == "products.import");
            Assert.Equal(("seller-user", "10"), (audit.UserId, audit.EntityId));
        }

        var log = await PaymentHttpTests.JsonAsync(await seller.GetAsync("/api/v1/seller/products/bulk/imports"));
        var entry = Assert.Single(log.EnumerateArray());
        Assert.Equal(("products.csv", 3, 1, 2, "DoneWithSkippedRows"), (entry.GetProperty("fileName").GetString(), entry.GetProperty("rows").GetInt32(),
            entry.GetProperty("added").GetInt32(), entry.GetProperty("skipped").GetInt32(), entry.GetProperty("status").GetString()));
        using var other = await fixture.ClientAsync("Manufacturer", "other-seller", 12);
        Assert.Empty((await PaymentHttpTests.JsonAsync(await other.GetAsync("/api/v1/seller/products/bulk/imports"))).EnumerateArray());

        using var retailer = await fixture.ClientAsync("Retailer", "retailer-user", 30);
        Assert.Equal(HttpStatusCode.Forbidden, (await retailer.PostAsync("/api/v1/seller/products/bulk/import", File(csv))).StatusCode);
    }

    [Fact]
    public async Task An_existing_sku_updates_its_product_only_when_asked_and_keeps_the_other_variantsAsync()
    {
        var (fixture, category) = await StartAsync();
        await using var _ = fixture;
        using var seller = await fixture.ClientAsync("Manufacturer", "seller-user", 10);
        var csv = $"{Header}\nPUFFER-L,Puffer jacket v2,{category},piece,400,450,60,12,60:450|200:400,77";

        var refused = await PaymentHttpTests.JsonAsync(await seller.PostAsync("/api/v1/seller/products/bulk/import", File(csv)));
        Assert.Equal(1, refused.GetProperty("skipped").GetInt32());
        var result = await PaymentHttpTests.JsonAsync(await seller.PostAsync("/api/v1/seller/products/bulk/import?updateExisting=true", File(csv)));
        Assert.Equal(1, result.GetProperty("updated").GetInt32());
        Assert.Equal(1L, result.GetProperty("products")[0].GetProperty("productId").GetInt64());

        using var scope = fixture.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MarketplaceDbContext>();
        var product = await db.Products.SingleAsync(p => p.Id == 1);
        Assert.Equal(("Puffer jacket v2", ProductStatus.Active, 60, 12m, 400m, 450m), (product.Title, product.Status, product.Moq, product.GstRate, product.PriceFrom, product.PriceTo));
        var variants = await db.ProductVariants.Where(v => v.ProductId == 1).OrderBy(v => v.Id).ToListAsync();
        Assert.Equal([("PUFFER-L", 77), ("PUFFER-XS", 10)], variants.Select(v => (v.Sku, v.StockQty)));
        Assert.Equal(1, await db.Products.CountAsync(p => p.Title == "Puffer jacket v2")); // updated, not duplicated
    }

    [Fact]
    public async Task Bad_files_are_refused_and_the_error_report_is_safe_to_open_in_a_spreadsheetAsync()
    {
        var (fixture, category) = await StartAsync();
        await using var _ = fixture;
        using var seller = await fixture.ClientAsync("Manufacturer", "seller-user", 10);
        var missing = await seller.PostAsync("/api/v1/seller/products/bulk/preview", File("sku,name\nA,B"));
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Contains("Missing required column", await missing.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, (await seller.PostAsync("/api/v1/seller/products/bulk/preview", File(Header + "\nA", "products.xlsx"))).StatusCode);

        var report = await seller.PostAsync("/api/v1/seller/products/bulk/preview?format=csv", File($"{Header}\n@SUM(A1),Twill,{category},metre,1,1,1,5,,"));
        Assert.Equal("text/csv", report.Content.Headers.ContentType?.MediaType);
        var lines = (await report.Content.ReadAsStringAsync()).TrimStart('﻿').Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("row,sku,field,message", lines[0]);
        Assert.StartsWith("2,'@SUM(A1),sku,", lines[1]);

        var template = await seller.GetAsync("/api/v1/seller/products/bulk/template");
        Assert.StartsWith("sku,name,category,unit,price_min,price_max,moq,width_in,gsm,composition,tier_prices,gst_rate", (await template.Content.ReadAsStringAsync()).TrimStart('﻿'));
    }
}
