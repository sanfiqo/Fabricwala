using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using TextileConnect.Api;

namespace TextileConnect.Tests;

public sealed class SavedSearchHttpTests
{
    [Fact]
    public async Task Search_round_trip_preserves_filters_and_is_private_to_memberAsync()
    {
        await using var fixture = await MarketplaceHttpFixture.StartAsync(app => app.MapSavedSearchEndpoints());
        using var buyer = await fixture.ClientAsync("Retailer", "buyer-a", 101);
        using var colleague = await fixture.ClientAsync("Retailer", "buyer-b", 101);
        const string path = "/api/v1/saved-searches";
        var input = new { name = "Summer", filters = new { q = "cotton & silk", minPrice = 70, maxPrice = 100, maxMoq = 50, colour = "Blue", sort = "price-asc" } };
        using var created = await buyer.PostAsJsonAsync(path, input);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
        var list = await buyer.GetFromJsonAsync<JsonElement>(path + "?page=1&pageSize=10");
        var filters = list.GetProperty("items")[0].GetProperty("filters");
        Assert.Equal("cotton & silk", filters.GetProperty("q").GetString());
        Assert.Equal(50, filters.GetProperty("maxMoq").GetInt32());
        Assert.Equal("Blue", filters.GetProperty("colour").GetString());
        Assert.Equal("price-asc", filters.GetProperty("sort").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await colleague.GetAsync($"{path}/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await buyer.DeleteAsync($"{path}/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await buyer.GetAsync($"{path}/{id}")).StatusCode);
    }
}
