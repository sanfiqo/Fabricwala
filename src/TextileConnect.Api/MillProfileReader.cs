using Microsoft.EntityFrameworkCore;
using TextileConnect.Application.Businesses;
using TextileConnect.Domain.Businesses;
using TextileConnect.Domain.Catalogue;
using TextileConnect.Domain;
using TextileConnect.Infrastructure.Persistence;

namespace TextileConnect.Api;

/// <summary>
/// Builds the mill profile (spec docs/ui-v3/27, FM-301/302/308) from the MillProfiles row, orders and products. Rules are in docs/MILL_PROFILE.md:
/// "Verified" only where an admin check is stored with its date, and computed rates only once there are enough orders.
/// </summary>
public sealed class MillProfileReader(MarketplaceDbContext db, TimeProvider clock)
{
    /// <summary>Response rate and reply time use paid orders of the last 90 days; repeat buyers use the last 365 days.</summary>
    public const int ResponseWindowDays = 90;
    public const int RepeatWindowDays = 365;
    /// <summary>Fewer decided orders (or buyers) than this and the rate is not shown: two orders say nothing about a mill.</summary>
    public const int MinimumSample = 3;
    public const int AboutMinLengthForStrength = 150;

    public async Task<MillProfileResponse> ProfileAsync(long businessId, CancellationToken ct)
    {
        var profile = await db.MillProfiles.AsNoTracking().SingleOrDefaultAsync(x => x.BusinessId == businessId, ct);
        var year = clock.GetUtcNow().UtcDateTime.Year;
        return new(profile?.About, profile?.YearEstablished, profile?.YearEstablished is { } founded ? year - founded : null, profile?.MonthlyCapacity, profile?.CapacityUnit,
            profile?.LeadTimeDays, profile?.MachineCount, MillProfileRules.Names(profile?.Certificates ?? MillCertificate.None), await MetricsAsync(businessId, ct));
    }

    public async Task<MillMetrics> MetricsAsync(long businessId, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var minOrder = await db.Products.AsNoTracking().Where(x => x.SellerBusinessId == businessId && x.Status == ProductStatus.Active && !x.IsDeleted)
            .OrderBy(x => x.Moq).Select(x => new { x.Moq, x.Unit }).FirstOrDefaultAsync(ct);

        // A paid order gets an accept deadline. Answered = accepted or rejected by the mill; missed = cancelled before it was accepted (the deadline passed).
        var since = now.AddDays(-ResponseWindowDays);
        var decided = await db.SellerOrders.AsNoTracking()
            .Where(x => x.ManufacturerBusinessId == businessId && x.AcceptDeadlineUtc != null && x.PlacedAtUtc >= since && x.Status != SellerOrderStatus.Pending)
            .Select(x => new { x.Status, x.PlacedAtUtc, x.AcceptedAt }).ToListAsync(ct);
        var answered = decided.Count(x => x.AcceptedAt != null || x.Status == SellerOrderStatus.Rejected);
        var missed = decided.Count(x => x.AcceptedAt == null && x.Status == SellerOrderStatus.Cancelled);
        int? responseRate = answered + missed >= MinimumSample ? (int)Math.Round(100m * answered / (answered + missed), MidpointRounding.AwayFromZero) : null;
        var replies = decided.Where(x => x.AcceptedAt != null).Select(x => (decimal)(x.AcceptedAt!.Value - x.PlacedAtUtc).TotalHours).Order().ToList();
        decimal? replyHours = replies.Count >= MinimumSample ? decimal.Round(replies[replies.Count / 2], 1, MidpointRounding.AwayFromZero) : null; // median (upper middle)

        var repeatSince = now.AddDays(-RepeatWindowDays);
        var perBuyer = await db.SellerOrders.AsNoTracking()
            .Where(x => x.ManufacturerBusinessId == businessId && x.AcceptedAt != null && x.PlacedAtUtc >= repeatSince && x.Status != SellerOrderStatus.Rejected && x.Status != SellerOrderStatus.Cancelled)
            .GroupBy(x => x.Order!.RetailerBusinessId).Select(x => x.Count()).ToListAsync(ct);
        int? repeat = perBuyer.Count >= MinimumSample ? (int)Math.Round(100m * perBuyer.Count(x => x >= 2) / perBuyer.Count, MidpointRounding.AwayFromZero) : null;
        return new(minOrder?.Moq, minOrder?.Unit, responseRate, replyHours, repeat);
    }

    /// <summary>
    /// GST is Verified when the business was approved by an admin (who and when are stored) with a GSTIN and a GST document on file; the date is the approval date.
    /// Nothing else has an admin check record yet (P15.2), so the address and certificates are at most SelfDeclared. The factory video is not built yet.
    /// </summary>
    public async Task<IReadOnlyList<VerificationItem>> VerificationAsync(long businessId, CancellationToken ct)
    {
        var business = await db.Businesses.AsNoTracking().Where(x => x.Id == businessId).Select(x => new { x.Gstin, x.VerificationStatus, x.ApprovedAtUtc, x.ApprovedByUserId }).SingleOrDefaultAsync(ct);
        var gstDocument = await db.BusinessDocuments.AnyAsync(x => x.BusinessId == businessId && x.DocumentType == BusinessDocumentType.Gst && x.Status != BusinessDocumentStatus.Rejected, ct);
        var hasAddress = await db.BusinessAddresses.AnyAsync(x => x.BusinessId == businessId && x.AddressType == AddressType.Pickup, ct);
        var certificates = await db.MillProfiles.AsNoTracking().Where(x => x.BusinessId == businessId).Select(x => x.Certificates).SingleOrDefaultAsync(ct);

        var gstChecked = business is not null && !string.IsNullOrEmpty(business.Gstin) && gstDocument && business.VerificationStatus == VerificationStatus.Approved
            && business.ApprovedAtUtc is not null && business.ApprovedByUserId is not null;
        var items = new List<VerificationItem>
        {
            gstChecked ? new("Gst", Verified, business!.ApprovedAtUtc) : new("Gst", string.IsNullOrEmpty(business?.Gstin) ? NotProvided : SelfDeclared, null),
            new("Address", hasAddress ? SelfDeclared : NotProvided, null),
            new("FactoryVideo", NotProvided, null)
        };
        foreach (var certificate in new[] { MillCertificate.OekoTex, MillCertificate.Iso, MillCertificate.Gots })
            items.Add(new(certificate.ToString(), certificates.HasFlag(certificate) ? SelfDeclared : NotProvided, null));
        return items;
    }

    /// <summary>The 10 items of spec 27, 10% each. Logo and cover, trade terms, a verified address, the factory video and photos cannot be done yet.</summary>
    public async Task<ProfileStrength> StrengthAsync(long businessId, MillProfileResponse profile, IReadOnlyList<VerificationItem> verification, CancellationToken ct)
    {
        var activeProducts = await db.Products.CountAsync(x => x.SellerBusinessId == businessId && x.Status == ProductStatus.Active && !x.IsDeleted, ct);
        string StatusOf(string type) => verification.Single(x => x.Type == type).Status;
        var items = new List<ProfileStrengthItem>
        {
            new("LogoAndCover", false, false),
            new("About", (profile.About?.Length ?? 0) >= AboutMinLengthForStrength, true),
            new("FiveProducts", activeProducts >= 5, true),
            new("CapacityAndLeadTime", profile.MonthlyCapacity is not null && profile.LeadTimeDays is not null, true),
            new("TradeTerms", false, false),
            new("GstVerified", StatusOf("Gst") == Verified, true),
            new("AddressVerified", StatusOf("Address") == Verified, false),
            new("FactoryVideo", false, false),
            new("Certificate", profile.Certificates.Count > 0, true),
            new("FactoryPhotos", false, false)
        };
        return new(items.Count(x => x.Done) * 10, items);
    }

    public const string Verified = "Verified";
    public const string SelfDeclared = "SelfDeclared";
    public const string NotProvided = "NotProvided";
}
