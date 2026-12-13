using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using TextileConnect.Api;

namespace TextileConnect.Tests;

public sealed class SampleFlowTests
{
    [Fact]
    public async Task Sample_retries_and_revision_respect_roles_and_versionAsync()
    {
        await using var fixture = await MarketplaceHttpFixture.StartAsync(app => app.MapSampleRequestEndpoints());
        await CatalogueHttpTests.SeedAsync(fixture);
        using var buyer = await fixture.ClientAsync("Retailer", "buyer", 30);
        using var seller = await fixture.ClientAsync("Manufacturer", "seller", 10);
        using var other = await fixture.ClientAsync("Manufacturer", "other", 20);
        const string path = "/api/v1/sample-requests";
        var input = new { productId = 1, requestKey = Guid.NewGuid(), note = "Blue" };
        async Task<JsonElement> Post(HttpClient client, string url, object body)
        {
            using var res = await client.PostAsJsonAsync(url, body);
            res.EnsureSuccessStatusCode();
            return (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("request");
        }
        var current = await Post(buyer, path, input);
        var id = current.GetProperty("id").GetInt64();
        Assert.Equal(id, (await Post(buyer, path, input)).GetProperty("id").GetInt64());
        var url = $"{path}/{id}";
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(url)).StatusCode);
        foreach (var status in new[] { "Accepted", "Dispatched", "RevisionRequested", "Accepted", "Dispatched", "Approved" })
        {
            var supplier = status is "Accepted" or "Dispatched";
            var change = new { status, expectedVersion = current.GetProperty("version").GetInt32(), note = "Colour", trackingReference = status == "Dispatched" ? "TEST-1" : null };
            current = await Post(supplier ? seller : buyer, url + (supplier ? "/respond" : "/decisions"), change);
            Assert.Equal(status, current.GetProperty("status").GetString());
        }
        var detail = await buyer.GetFromJsonAsync<JsonElement>(url);
        Assert.Equal(7, detail.GetProperty("history").GetArrayLength());
    }
}
