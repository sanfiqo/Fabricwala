using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TextileConnect.Application.Businesses;
using TextileConnect.Application.Common;
using TextileConnect.Domain.Businesses;
using TextileConnect.Domain.Catalogue;
using TextileConnect.Infrastructure.Persistence;

namespace TextileConnect.Api;

public static class SourcingDirectoryEndpoints
{
    public sealed record Profile(long Id, string DisplayName, BusinessKind? BusinessKind, string? City);
    public sealed record KindFacet(BusinessKind BusinessKind, string Name, int Count);
    public sealed record Visibility(bool Listed);

    public static void MapSourcingDirectoryEndpoints(this WebApplication app)
    {
        var suppliers = app.MapGroup("/api/v1/suppliers").RequireRateLimiting("search");
        suppliers.MapGet("", (string? q, long? cityId, BusinessKind? businessKind, int? maxMoq, int? page,
            int? pageSize, MarketplaceDbContext db, CancellationToken ct) =>
            ListAsync(Suppliers(db), q, cityId, businessKind, maxMoq, page, pageSize, db, ct))
            .Produces<PagedResponse<Profile>>();
        suppliers.MapGet("/{id:long}", (long id, MarketplaceDbContext db, CancellationToken ct) =>
            DetailAsync(Suppliers(db), id, db, ct)).Produces<Profile>();
        suppliers.MapGet("/facets", async (string? q, long? cityId, int? maxMoq, MarketplaceDbContext db, CancellationToken ct) =>
        {
            var counts = await Filter(Suppliers(db), q, cityId, null, maxMoq, db)
                .Where(x => x.BusinessKind != null)
                .GroupBy(x => x.BusinessKind!.Value)
                .Select(g => new { Kind = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Kind, x => x.Count, ct);
            return Results.Ok(BusinessOnboarding.Options.Where(x => x.BusinessType == BusinessType.Manufacturer)
                .Select(x => new KindFacet(x.BusinessKind, x.Name, counts.GetValueOrDefault(x.BusinessKind))).ToArray());
        }).Produces<KindFacet[]>();

        var buyers = app.MapGroup("/api/v1/buyers").RequireRateLimiting("search").RequireAuthorization("ApprovedBusiness")
            .RequireAuthorization(policy => policy.RequireRole("Manufacturer"));
        buyers.MapGet("", (string? q, long? cityId, BusinessKind? businessKind, int? page, int? pageSize,
            MarketplaceDbContext db, CancellationToken ct) =>
            ListAsync(Buyers(db), q, cityId, businessKind, null, page, pageSize, db, ct))
            .Produces<PagedResponse<Profile>>();
        buyers.MapGet("/{id:long}", (long id, MarketplaceDbContext db, CancellationToken ct) =>
            DetailAsync(Buyers(db), id, db, ct)).Produces<Profile>();

        var visibility = app.MapGroup("/api/v1/businesses/me/buyer-directory")
            .RequireAuthorization("ApprovedBusiness").RequireAuthorization(policy => policy.RequireRole("Retailer"));
        visibility.MapGet("", async (ClaimsPrincipal principal, MarketplaceDbContext db, CancellationToken ct) =>
        {
            var business = await OwnerBusinessAsync(principal, db, ct);
            return business is null ? Results.Forbid() : Results.Ok(new Visibility(business.BuyerDirectoryListed));
        }).Produces<Visibility>();
        visibility.MapPut("", async (Visibility request, ClaimsPrincipal principal, MarketplaceDbContext db, CancellationToken ct) =>
        {
            var business = await OwnerBusinessAsync(principal, db, ct);
            if (business is null) return Results.Forbid();
            if (business.BuyerDirectoryListed != request.Listed)
            {
                business.BuyerDirectoryListed = request.Listed;
                business.UpdatedAtUtc = DateTime.UtcNow;
                await db.SaveChangesAsync(ct);
            }
            return Results.Ok(new Visibility(business.BuyerDirectoryListed));
        }).Produces<Visibility>();
    }

    private static IQueryable<Business> Approved(MarketplaceDbContext db, BusinessType type) =>
        db.Businesses.AsNoTracking().Where(b => b.BusinessType == type
            && b.VerificationStatus == VerificationStatus.Approved && !b.IsDeleted);

    private static IQueryable<Business> Suppliers(MarketplaceDbContext db) => Approved(db, BusinessType.Manufacturer);
    private static IQueryable<Business> Buyers(MarketplaceDbContext db) =>
        Approved(db, BusinessType.Retailer).Where(b => b.BuyerDirectoryListed);

    private static IQueryable<Business> Filter(IQueryable<Business> query, string? q, long? cityId, BusinessKind? businessKind,
        int? maxMoq, MarketplaceDbContext db)
    {
        var term = q?.Trim();
        if (term?.Length > 100 || cityId is <= 0 || maxMoq is <= 0
            || businessKind is { } kind && BusinessOnboarding.Find(kind) is null)
            throw new RuleViolationException("invalid_directory_filter", "The directory filter is invalid.", 400);

        if (!string.IsNullOrEmpty(term)) query = query.Where(b => b.DisplayName.Contains(term));
        if (cityId.HasValue) query = query.Where(b => db.BusinessAddresses.Any(a => a.BusinessId == b.Id && a.CityId == cityId
            && a.AddressType == AddressType.Registered));
        if (businessKind.HasValue) query = query.Where(b => b.BusinessKind == businessKind);
        if (maxMoq.HasValue) query = query.Where(b => db.Products.Any(p => p.SellerBusinessId == b.Id
            && p.Status == ProductStatus.Active && !p.IsDeleted && p.Moq <= maxMoq));
        return query;
    }

    private static async Task<IResult> ListAsync(IQueryable<Business> query, string? q, long? cityId,
        BusinessKind? businessKind, int? maxMoq, int? page, int? pageSize, MarketplaceDbContext db, CancellationToken ct)
    {
        var current = page ?? 1;
        var size = pageSize ?? 20;
        if (current is < 1 or > 1_000_000 || size is < 1 or > 100)
            throw new RuleViolationException("invalid_page", "Enter a valid page and page size.", 400);
        query = Filter(query, q, cityId, businessKind, maxMoq, db);
        var total = await query.CountAsync(ct);
        var results = await Profiles(query.OrderBy(b => b.DisplayName).ThenBy(b => b.Id)
            .Skip((current - 1) * size).Take(size), db).ToListAsync(ct);
        return Results.Ok(new PagedResponse<Profile>(results, total, current, size));
    }

    private static async Task<IResult> DetailAsync(IQueryable<Business> query, long id, MarketplaceDbContext db, CancellationToken ct)
    {
        var result = await Profiles(query.Where(b => b.Id == id), db).SingleOrDefaultAsync(ct);
        return result is null ? Results.NotFound() : Results.Ok(result);
    }

    private static IQueryable<Profile> Profiles(IQueryable<Business> query, MarketplaceDbContext db) =>
        query.Select(b => new Profile(b.Id, b.DisplayName, b.BusinessKind,
            (from address in db.BusinessAddresses
             join city in db.Cities on address.CityId equals city.Id
             where address.BusinessId == b.Id && address.AddressType == AddressType.Registered
             orderby address.Id
             select city.Name).FirstOrDefault()));

    private static Task<Business?> OwnerBusinessAsync(ClaimsPrincipal principal, MarketplaceDbContext db, CancellationToken ct)
    {
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null) return Task.FromResult<Business?>(null);
        return (from member in db.BusinessUsers
                join business in db.Businesses on member.BusinessId equals business.Id
                where member.UserId == userId && member.Role == BusinessMemberRole.Owner
                    && business.BusinessType == BusinessType.Retailer
                    && business.VerificationStatus == VerificationStatus.Approved && !business.IsDeleted
                select business).SingleOrDefaultAsync(ct);
    }
}
