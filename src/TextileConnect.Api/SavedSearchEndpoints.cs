using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TextileConnect.Application.Businesses;
using TextileConnect.Application.Common;
using TextileConnect.Domain.Catalogue;
using TextileConnect.Infrastructure.Persistence;

namespace TextileConnect.Api;

public static class SavedSearchEndpoints
{
    public sealed record Input(string? Name, CatalogueQuery? Filters);
    public sealed record Search(long Id, string Name, CatalogueQuery Filters, DateTime CreatedAtUtc, DateTime UpdatedAtUtc);

    public static void MapSavedSearchEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/saved-searches").RequireAuthorization("ApprovedBusiness")
            .RequireAuthorization(policy => policy.RequireRole("Retailer", "Manufacturer"));

        group.MapGet("", async (int? page, int? pageSize, ClaimsPrincipal principal,
            ICurrentBusiness current, MarketplaceDbContext db, CancellationToken ct) =>
        {
            var number = page ?? 1;
            var size = pageSize ?? 20;
            if (number is < 1 or > 1_000_000 || size is < 1 or > 100) return Results.BadRequest();
            var query = ForMember(principal, current, db).AsNoTracking();
            var total = await query.CountAsync(ct);
            var rows = await query.OrderByDescending(x => x.UpdatedAtUtc).ThenByDescending(x => x.Id)
                .Skip((number - 1) * size).Take(size).ToListAsync(ct);
            return Results.Ok(new PagedResponse<Search>(rows.Select(ToResponse).ToList(), total, number, size));
        }).Produces<PagedResponse<Search>>();

        group.MapPost("", async (Input input, ClaimsPrincipal principal, ICurrentBusiness current,
            MarketplaceDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var (name, filters) = Validate(input);
            var now = clock.GetUtcNow().UtcDateTime;
            var row = new SavedCatalogueSearch
            {
                BusinessId = current.RequireBusinessId(), UserId = UserId(principal),
                Name = name, FiltersJson = JsonSerializer.Serialize(filters), CreatedAtUtc = now, UpdatedAtUtc = now
            };
            db.SavedCatalogueSearches.Add(row);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/v1/saved-searches/{row.Id}", ToResponse(row));
        }).Produces<Search>(StatusCodes.Status201Created);

        group.MapGet("/{id:long}", async (long id, ClaimsPrincipal principal, ICurrentBusiness current,
            MarketplaceDbContext db, CancellationToken ct) =>
        {
            var row = await ForMember(principal, current, db).AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
            return row is null ? Results.NotFound() : Results.Ok(ToResponse(row));
        }).Produces<Search>();

        group.MapPut("/{id:long}", async (long id, Input input, ClaimsPrincipal principal, ICurrentBusiness current,
            MarketplaceDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var row = await ForMember(principal, current, db).SingleOrDefaultAsync(x => x.Id == id, ct);
            if (row is null) return Results.NotFound();
            var (name, filters) = Validate(input);
            row.Name = name;
            row.FiltersJson = JsonSerializer.Serialize(filters);
            row.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
            await db.SaveChangesAsync(ct);
            return Results.Ok(ToResponse(row));
        }).Produces<Search>();

        group.MapDelete("/{id:long}", async (long id, ClaimsPrincipal principal, ICurrentBusiness current,
            MarketplaceDbContext db, CancellationToken ct) =>
        {
            var row = await ForMember(principal, current, db).SingleOrDefaultAsync(x => x.Id == id, ct);
            if (row is not null)
            {
                db.SavedCatalogueSearches.Remove(row);
                await db.SaveChangesAsync(ct);
            }
            return Results.NoContent();
        }).Produces(StatusCodes.Status204NoContent);
    }

    private static string UserId(ClaimsPrincipal principal) =>
        principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException();

    private static IQueryable<SavedCatalogueSearch> ForMember(ClaimsPrincipal principal, ICurrentBusiness current, MarketplaceDbContext db)
    {
        var businessId = current.RequireBusinessId();
        var userId = UserId(principal);
        return db.SavedCatalogueSearches.Where(x => x.BusinessId == businessId && x.UserId == userId);
    }

    private static (string Name, CatalogueQuery Filters) Validate(Input input)
    {
        var name = input.Name?.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100 || input.Filters is null || !input.Filters.IsValid)
            throw new RuleViolationException("invalid_saved_search", "Enter a name and valid catalogue filters.", 400);

        return (name, input.Filters with
        {
            Page = 1,
            PageSize = 20,
            Pincode = null
        });
    }

    private static Search ToResponse(SavedCatalogueSearch row) =>
        new(row.Id, row.Name, JsonSerializer.Deserialize<CatalogueQuery>(row.FiltersJson)!, row.CreatedAtUtc, row.UpdatedAtUtc);
}
