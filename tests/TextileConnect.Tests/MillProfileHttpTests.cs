using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using TextileConnect.Api;
using TextileConnect.Domain;
using TextileConnect.Domain.Businesses;
using TextileConnect.Domain.Orders;
using TextileConnect.Infrastructure.Persistence;

namespace TextileConnect.Tests;

public sealed class MillProfileHttpTests
{
    private static Task<MarketplaceHttpFixture> StartAsync() => PaymentHttpTests.StartAsync(app => { app.MapStorefrontEndpoints(); app.MapMillProfileEndpoints(); });

    private static object Profile(string about = "Knitwear mill in Ludhiana", decimal? capacity = 50000, string? unit = "Piece", int? lead = 21, string[]? certificates = null) =>
        new { about, yearEstablished = 1998, monthlyCapacity = capacity, capacityUnit = unit, leadTimeDays = lead, machineCount = 40, certificates = certificates ?? ["Gots"] };

    private static string StatusOf(JsonElement verification, string type) =>
        verification.EnumerateArray().Single(x => x.GetProperty("type").GetString() == type).GetProperty("status").GetString()!;

    [Fact]
    public async Task A_mill_edits_its_profile_and_the_storefront_shows_it_with_honest_verificationAsync()
    {
        await using var fixture = await StartAsync();
        using var seller = await fixture.ClientAsync("Manufacturer", "seller-user", 10);
        var saved = await PaymentHttpTests.JsonAsync(await seller.PutAsJsonAsync("/api/v1/seller/profile", Profile()));
        var profile = saved.GetProperty("profile");
        Assert.Equal((50000m, "Piece", 21, 40), (profile.GetProperty("monthlyCapacity").GetDecimal(), profile.GetProperty("capacityUnit").GetString(),
            profile.GetProperty("leadTimeDays").GetInt32(), profile.GetProperty("machineCount").GetInt32()));
        Assert.Equal(DateTime.UtcNow.Year - 1998, profile.GetProperty("yearsInBusiness").GetInt32());
        Assert.Equal((20, "Piece"), (profile.GetProperty("metrics").GetProperty("minOrderQuantity").GetInt32(), profile.GetProperty("metrics").GetProperty("minOrderUnit").GetString()));

        // no GSTIN on this business, no check record for the address or certificates: nothing may say Verified
        var verification = saved.GetProperty("verification");
        Assert.Equal(("NotProvided", "SelfDeclared", "SelfDeclared", "NotProvided"), (StatusOf(verification, "Gst"), StatusOf(verification, "Address"), StatusOf(verification, "Gots"), StatusOf(verification, "Iso")));
        Assert.DoesNotContain(verification.EnumerateArray(), x => x.GetProperty("status").GetString() == "Verified");
        var strength = saved.GetProperty("strength");
        Assert.Equal(20, strength.GetProperty("percent").GetInt32()); // capacity and lead time, a certificate; the about text is too short and there are only 2 products
        Assert.Equal(10, strength.GetProperty("items").GetArrayLength());

        using var guest = await fixture.ClientAsync(null);
        var store = await PaymentHttpTests.JsonAsync(await guest.GetAsync("/api/v1/storefronts/10"));
        Assert.Equal(21, store.GetProperty("profile").GetProperty("leadTimeDays").GetInt32());
        Assert.Equal("SelfDeclared", StatusOf(store.GetProperty("verification"), "Gots"));
        Assert.True(store.GetProperty("products").GetArrayLength() > 0);

        // clearing works, and the edit belongs to the signed-in business only
        await seller.PutAsJsonAsync("/api/v1/seller/profile", Profile(capacity: null, unit: null, lead: null, certificates: []));
        var cleared = (await PaymentHttpTests.JsonAsync(await guest.GetAsync("/api/v1/storefronts/10"))).GetProperty("profile");
        Assert.Equal(JsonValueKind.Null, cleared.GetProperty("monthlyCapacity").ValueKind);
        using var other = await fixture.ClientAsync("Manufacturer", "other-seller", 12);
        Assert.Equal(JsonValueKind.Null, (await PaymentHttpTests.JsonAsync(await other.GetAsync("/api/v1/seller/profile"))).GetProperty("profile").GetProperty("about").ValueKind);
        using var retailer = await fixture.ClientAsync("Retailer", "retailer-user", 30);
        Assert.Equal(HttpStatusCode.Forbidden, (await retailer.PutAsJsonAsync("/api/v1/seller/profile", Profile())).StatusCode);
    }

    [Theory]
    [InlineData(null, "Piece", 21, "Gots")] // a unit without a capacity
    [InlineData(5000, null, 21, "Gots")] // a capacity without its unit
    [InlineData(5000, "Piece", 0, "Gots")]
    [InlineData(5000, "Piece", 21, "Bluesign")]
    [InlineData(-1, "Piece", 21, "Gots")]
    public async Task A_profile_that_breaks_a_rule_is_refusedAsync(int? capacity, string? unit, int lead, string certificate)
    {
        await using var fixture = await StartAsync();
        using var seller = await fixture.ClientAsync("Manufacturer", "seller-user", 10);
        var response = await seller.PutAsJsonAsync("/api/v1/seller/profile", Profile(capacity: capacity, unit: unit, lead: lead, certificates: [certificate]));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await seller.PutAsJsonAsync("/api/v1/seller/profile", new { about = new string('a', 2001) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await seller.PutAsJsonAsync("/api/v1/seller/profile", new { yearEstablished = DateTime.UtcNow.Year + 1 })).StatusCode);
    }

    [Fact]
    public async Task Rates_come_from_real_orders_and_gst_is_verified_only_with_an_approval_recordAsync()
    {
        await using var fixture = await StartAsync();
        using (var scope = fixture.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MarketplaceDbContext>();
            var business = db.Businesses.Single(x => x.Id == 10);
            business.Gstin = "03ABCDE1234F1Z5"; business.ApprovedAtUtc = new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc); business.ApprovedByUserId = "admin-user";
            db.BusinessDocuments.Add(new BusinessDocument { BusinessId = 10, DocumentType = BusinessDocumentType.Gst, FileKey = "gst.pdf" });
            var now = DateTime.UtcNow;
            void Add(long retailer, string status, double? acceptedAfterHours, int daysAgo = 5)
            {
                var placed = now.AddDays(-daysAgo);
                db.SellerOrders.Add(new SellerOrder
                {
                    Order = new Order { OrderNumber = $"M-{Guid.NewGuid():N}"[..20], RetailerBusinessId = retailer, PaymentStatus = PaymentStatus.Paid, PlacedAtUtc = placed },
                    ManufacturerBusinessId = 10, Status = status, PlacedAtUtc = placed, AcceptDeadlineUtc = placed.AddHours(24),
                    AcceptedAt = acceptedAfterHours is { } h ? placed.AddHours(h) : null
                });
            }
            Add(30, SellerOrderStatus.Delivered, 2); Add(30, SellerOrderStatus.Accepted, 4); Add(31, SellerOrderStatus.Accepted, 6); Add(32, SellerOrderStatus.Dispatched, 1);
            Add(31, SellerOrderStatus.Rejected, null); Add(33, SellerOrderStatus.Cancelled, null); // one rejected (an answer), one missed
            Add(33, SellerOrderStatus.Cancelled, null, daysAgo: 200); // too old for the response rate
            db.SaveChanges();
        }
        using var guest = await fixture.ClientAsync(null);
        var store = await PaymentHttpTests.JsonAsync(await guest.GetAsync("/api/v1/storefronts/10"));
        var metrics = store.GetProperty("profile").GetProperty("metrics");
        Assert.Equal(83, metrics.GetProperty("responseRatePercent").GetInt32()); // 5 answered of 6
        Assert.Equal(4m, metrics.GetProperty("replyTimeHours").GetDecimal()); // median of 1, 2, 4, 6 (upper middle)
        Assert.Equal(33, metrics.GetProperty("repeatBuyerPercent").GetInt32()); // buyers 30 (2 orders), 31, 32
        var gst = store.GetProperty("verification").EnumerateArray().Single(x => x.GetProperty("type").GetString() == "Gst");
        Assert.Equal("Verified", gst.GetProperty("status").GetString());
        Assert.Equal(new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc), gst.GetProperty("checkedAt").GetDateTime().ToUniversalTime());

        using var otherSeller = await fixture.ClientAsync("Manufacturer", "other-seller", 12);
        var other = await PaymentHttpTests.JsonAsync(await otherSeller.GetAsync("/api/v1/seller/profile"));
        Assert.Equal(JsonValueKind.Null, other.GetProperty("profile").GetProperty("metrics").GetProperty("responseRatePercent").ValueKind); // no orders: no rate, not 0 %
    }

    [Fact]
    public async Task A_guest_does_not_get_the_mill_email_and_a_signed_in_buyer_doesAsync()
    {
        await using var fixture = await StartAsync();
        using (var scope = fixture.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MarketplaceDbContext>();
            db.Businesses.Single(x => x.Id == 10).Email = "sales@kapoorknits.example";
            db.SaveChanges();
        }
        using var guest = await fixture.ClientAsync(null);
        var forGuest = (await PaymentHttpTests.JsonAsync(await guest.GetAsync("/api/v1/storefronts/10"))).GetProperty("business");
        Assert.Equal(JsonValueKind.Null, forGuest.GetProperty("email").ValueKind);
        Assert.NotEqual(JsonValueKind.Null, forGuest.GetProperty("city").ValueKind);
        using var retailer = await fixture.ClientAsync("Retailer", "retailer-user", 30);
        Assert.Equal("sales@kapoorknits.example", (await PaymentHttpTests.JsonAsync(await retailer.GetAsync("/api/v1/storefronts/10"))).GetProperty("business").GetProperty("email").GetString());
    }
}
