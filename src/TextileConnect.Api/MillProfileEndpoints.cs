using Microsoft.EntityFrameworkCore;
using TextileConnect.Application.Businesses;
using TextileConnect.Domain.Businesses;
using TextileConnect.Infrastructure.Persistence;

namespace TextileConnect.Api;

/// <summary>
/// The mill edits its own profile: <c>GET /api/v1/seller/profile</c> (profile, verification list and strength meter) and <c>PUT /api/v1/seller/profile</c>
/// (replaces every field; send null to clear one). A mill may fill its profile while its approval is still pending; the storefront shows it only once approved.
/// </summary>
public static class MillProfileEndpoints
{
    public static void MapMillProfileEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/seller/profile").RequireAuthorization(policy => policy.RequireRole("Manufacturer"));
        group.MapGet("", async (ICurrentBusiness current, MarketplaceDbContext db, TimeProvider clock, CancellationToken ct) =>
            Results.Ok(await SellerViewAsync(new MillProfileReader(db, clock), current.RequireBusinessId(), ct)));

        group.MapPut("", async (MillProfileRequest request, ICurrentBusiness current, MarketplaceDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var businessId = current.RequireBusinessId();
            var certificates = MillProfileRules.Validate(request, clock.GetUtcNow().UtcDateTime.Year);
            var profile = await db.MillProfiles.SingleOrDefaultAsync(x => x.BusinessId == businessId, ct);
            if (profile is null) db.MillProfiles.Add(profile = new MillProfile { BusinessId = businessId });
            profile.About = string.IsNullOrWhiteSpace(request.About) ? null : request.About.Trim();
            profile.YearEstablished = request.YearEstablished;
            profile.MonthlyCapacity = request.MonthlyCapacity;
            profile.CapacityUnit = request.CapacityUnit;
            profile.LeadTimeDays = request.LeadTimeDays;
            profile.MachineCount = request.MachineCount;
            profile.Certificates = certificates;
            await db.SaveChangesAsync(ct);
            return Results.Ok(await SellerViewAsync(new MillProfileReader(db, clock), businessId, ct));
        });
    }

    private static async Task<SellerProfileResponse> SellerViewAsync(MillProfileReader reader, long businessId, CancellationToken ct)
    {
        var profile = await reader.ProfileAsync(businessId, ct);
        var verification = await reader.VerificationAsync(businessId, ct);
        return new(profile, verification, await reader.StrengthAsync(businessId, profile, verification, ct));
    }
}
