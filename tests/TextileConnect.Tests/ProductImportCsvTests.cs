using System.Text;
using TextileConnect.Application.Catalogue;
using TextileConnect.Application.Common;
using TextileConnect.Domain.Catalogue;

namespace TextileConnect.Tests;

public sealed class ProductImportCsvTests
{
    private const string Header = "sku,name,category,unit,price_min,price_max,moq,gst_rate,tier_prices,gsm,width_in,composition,stock";

    private static readonly ProductImportCsv.Context Context = new(
        text => text.ToLowerInvariant() is "shirting" or "7" ? 7 : null,
        new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase) { ["MINE-1"] = 50 },
        sku => string.Equals(sku, "THEIRS-1", StringComparison.OrdinalIgnoreCase));

    private static ProductImportPreview Check(string body, bool update = false) => ProductImportCsv.Check(Encoding.UTF8.GetBytes(Header + "\n" + body), Context, update);

    private static string FieldOf(ProductImportPreview preview, int row) => preview.Errors.First(x => x.Row == row).Field; // the first problem of the row

    [Fact]
    public void A_good_row_becomes_a_product_with_tiers_spec_and_stock()
    {
        var preview = Check("CT-1,\"Cotton, combed\",Shirting,metre,560,620,20,5,20:620|100:590|500:560,180,58,100% cotton,300");
        var row = Assert.Single(preview.Items);
        Assert.Empty(preview.Errors);
        Assert.Equal((1, 1, 0, 0), (preview.Rows, preview.Ready, preview.NeedFixing, preview.Updates));
        Assert.Equal("Cotton, combed", row.Name);
        Assert.Equal(ProductUnit.Metre, row.Unit);
        Assert.Equal([new SellerTierInput(20, 620), new SellerTierInput(100, 590), new SellerTierInput(500, 560)], row.Tiers);
        Assert.Equal("58 in wide, 180 GSM", row.FabricSpec);
        Assert.Equal("100% cotton", row.Material);
        Assert.Equal(300, row.Stock);
        Assert.Equal("create", row.Action);
    }

    [Fact]
    public void Without_tiers_one_price_starts_at_the_moq_and_different_min_and_max_need_tiers()
    {
        var preview = Check("A-1,Twill,7,kg,300,300,50,5,,,,,\nA-2,Twill,7,kg,280,300,50,5,,,,,");
        Assert.Equal([new SellerTierInput(50, 300)], Assert.Single(preview.Items).Tiers);
        Assert.Equal("tier_prices", FieldOf(preview, 3));
    }

    [Theory]
    [InlineData("B-1,Twill,Shirting,metres,300,300,50,5,,,,,", "unit")]
    [InlineData("B-1,Twill,Shirting,metre,300,280,50,5,,,,,", "price_max")]
    [InlineData("B-1,Twill,Shirting,metre,0,300,50,5,,,,,", "price_min")]
    [InlineData("B-1,Twill,Shirting,metre,300,300,0,5,,,,,", "moq")]
    [InlineData("B-1,Twill,Shirting,metre,300,300,2.5,5,,,,,", "moq")]
    [InlineData("B-1,Twill,Shirting,metre,300,300,50,,,,,,", "gst_rate")]
    [InlineData("B-1,Twill,Unknown,metre,300,300,50,5,,,,,", "category")]
    [InlineData("B-1,,Shirting,metre,300,300,50,5,,,,,", "name")]
    [InlineData("=cmd|'/C calc'!A0,Twill,Shirting,metre,300,300,50,5,,,,,", "sku")]
    [InlineData("THEIRS-1,Twill,Shirting,metre,300,300,50,5,,,,,", "sku")]
    [InlineData("MINE-1,Twill,Shirting,metre,300,300,50,5,,,,,", "sku")]
    [InlineData("B-1,Twill,Shirting,metre,280,300,50,5,100:300|50:280,,,,", "tier_prices")]
    [InlineData("B-1,Twill,Shirting,metre,280,300,50,5,50:280|100:300,,,,", "tier_prices")]
    [InlineData("B-1,Twill,Shirting,metre,280,300,20,5,50:300|100:280,,,,", "tier_prices")]
    [InlineData("B-1,Twill,Shirting,metre,270,300,50,5,50:300|100:280,,,,", "tier_prices")]
    [InlineData("B-1,Twill,Shirting,metre,280,300,50,5,50-300,,,,", "tier_prices")]
    [InlineData("B-1,Twill,Shirting,metre,300,300,50,5,,heavy,,,", "gsm")]
    [InlineData("B-1,Twill,Shirting,metre,300,300,50,5,,,,,-4", "stock")]
    public void A_row_that_breaks_a_rule_is_skipped_with_the_field_named(string row, string field)
    {
        var preview = Check(row + "\nOK-1,Twill,Shirting,metre,300,300,50,5,,,,,");
        Assert.Equal(field, FieldOf(preview, 2));
        Assert.Equal((2, 1, 1), (preview.Rows, preview.Ready, preview.NeedFixing)); // the good row still imports
    }

    [Fact]
    public void An_own_sku_updates_when_asked_a_sku_twice_in_the_file_fails_and_a_short_row_is_reported()
    {
        var preview = Check("MINE-1,Twill,Shirting,metre,300,300,50,5,,,,,\nC-1,Twill,Shirting,metre,300,300,50,5,,,,,\nc-1,Twill,Shirting,metre,300,300,50,5,,,,,\nD-1,Twill", update: true);
        Assert.Equal(50, preview.Items.Single(x => x.Sku == "MINE-1").ExistingProductId);
        Assert.Equal(1, preview.Updates);
        Assert.Equal("sku", FieldOf(preview, 4));
        Assert.Equal("row", FieldOf(preview, 5));
    }

    [Theory]
    [InlineData("sku,name,category,unit,price_min,price_max,gst_rate\nA,B,C,metre,1,1,5", "moq")]
    [InlineData(Header + ",colour\n", "colour")]
    [InlineData(Header + "\n", "no product rows")]
    [InlineData(Header + "\n\"A-1,Twill", "never closed")]
    public void A_file_without_the_required_columns_or_rows_is_rejected_whole(string text, string message)
    {
        var error = Assert.Throws<RuleViolationException>(() => ProductImportCsv.Check(Encoding.UTF8.GetBytes(text), Context, false));
        Assert.Equal(400, error.Status);
        Assert.Contains(message, error.Message);
    }

    [Fact]
    public void Files_that_are_not_utf8_text_or_too_long_are_rejected_and_header_case_and_a_bom_are_fine()
    {
        Assert.Throws<RuleViolationException>(() => ProductImportCsv.Check([0xFF, 0xFE, 0x00, 0x41], Context, false));
        Assert.Throws<RuleViolationException>(() => ProductImportCsv.Check(Encoding.UTF8.GetBytes(Header + "\nA\0,B"), Context, false));
        var rows = string.Concat(Enumerable.Range(1, ProductImportCsv.MaxRows + 1).Select(i => $"S-{i},Twill,Shirting,metre,300,300,50,5,,,,,\n"));
        Assert.Contains("more than 2000", Assert.Throws<RuleViolationException>(() => Check(rows)).Message);
        var bom = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(Header.ToUpperInvariant() + "\r\nE-1,Twill,Shirting,Metre,300,300,50,5,,,,,\r\n")).ToArray();
        Assert.Single(ProductImportCsv.Check(bom, Context, false).Items);
    }
}
