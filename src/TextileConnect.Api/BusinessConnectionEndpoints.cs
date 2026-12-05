using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;
using TextileConnect.Application.Businesses;
using TextileConnect.Application.Common;
using TextileConnect.Application.Features;
using TextileConnect.Domain.Businesses;
using TextileConnect.Domain.Network;
using TextileConnect.Domain.Notifications;
using TextileConnect.Infrastructure.Persistence;

namespace TextileConnect.Api;

public static class BusinessConnectionEndpoints
{
    public sealed record RequestInput(long BusinessId);
    public sealed record DecisionInput(ConnectionStatus Status, int? ExpectedVersion);
    public sealed record BlockInput(bool? Blocked, int? ExpectedVersion);
    public sealed record ConnectionView(long Id, long OtherBusinessId, string OtherBusiness, long RequestedByBusinessId,
        ConnectionStatus Status, bool BlockedByYou, bool CanMessage, int Version, DateTime UpdatedAtUtc);
    internal sealed record Participant(long BusinessId, BusinessType Type, BusinessMemberRole Role);

    public static void MapBusinessConnectionEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/connections").RequireAuthorization("ApprovedBusiness")
            .RequireAuthorization(policy => policy.RequireRole("Retailer", "Manufacturer")).RequireRateLimiting("search")
            .RequireFeature(Feature.BusinessNetwork);
        group.MapGet("", ListAsync).Produces<PagedResponse<ConnectionView>>();
        group.MapPost("", RequestAsync).Produces<ConnectionView>();
        group.MapPut("/{id:long}/decision", DecideAsync).Produces<ConnectionView>();
        group.MapPut("/{id:long}/block", BlockAsync).Produces<ConnectionView>();
    }

    private static async Task<IResult> ListAsync(ConnectionStatus? status, int? page, int? pageSize, ClaimsPrincipal principal,
        ICurrentBusiness current, MarketplaceDbContext db, CancellationToken ct)
    {
        var member = await MemberAsync(principal, current, db, ct);
        if (member is null) return Results.Forbid();
        if (status.HasValue && !Enum.IsDefined(status.Value) || !PageValid(page, pageSize)) return Results.BadRequest();
        var query = Visible(member.BusinessId, db).AsNoTracking();
        if (status.HasValue) query = query.Where(x => x.Status == status);
        var number = page ?? 1;
        var size = pageSize ?? 20;
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.UpdatedAtUtc).ThenByDescending(x => x.Id)
            .Skip((number - 1) * size).Take(size).ToListAsync(ct);
        var peerIds = rows.Select(x => OtherId(x, member.BusinessId)).Distinct().ToArray();
        var names = await db.Businesses.AsNoTracking().Where(x => peerIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.DisplayName, ct);
        return Results.Ok(new PagedResponse<ConnectionView>(rows.Select(x =>
            View(x, member.BusinessId, names.GetValueOrDefault(OtherId(x, member.BusinessId)) ?? string.Empty)).ToList(),
            total, number, size));
    }

    private static async Task<IResult> RequestAsync(RequestInput input, ClaimsPrincipal principal, ICurrentBusiness current,
        MarketplaceDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var member = await MemberAsync(principal, current, db, ct);
        if (member?.Role != BusinessMemberRole.Owner) return Results.Forbid();
        var peer = await db.Businesses.AsNoTracking().SingleOrDefaultAsync(x => x.Id == input.BusinessId
            && x.Id != member.BusinessId && !x.IsDeleted && x.VerificationStatus == VerificationStatus.Approved
            && (member.Type == BusinessType.Retailer ? x.BusinessType == BusinessType.Manufacturer
                : x.BusinessType == BusinessType.Retailer && x.BuyerDirectoryListed), ct);
        if (peer is null) return Results.NotFound();

        var buyer = member.Type == BusinessType.Retailer ? member.BusinessId : peer.Id;
        var supplier = member.Type == BusinessType.Manufacturer ? member.BusinessId : peer.Id;
        var row = await db.BusinessConnections.SingleOrDefaultAsync(x => x.BuyerBusinessId == buyer && x.SupplierBusinessId == supplier, ct);
        var now = clock.GetUtcNow().UtcDateTime;
        if (row is null)
        {
            row = new BusinessConnection { BuyerBusinessId = buyer, SupplierBusinessId = supplier,
                RequestedByBusinessId = member.BusinessId, CreatedAtUtc = now, UpdatedAtUtc = now };
            db.BusinessConnections.Add(row);
        }
        else
        {
            if (row.BuyerBlocked || row.SupplierBlocked) throw Rule("connection_unavailable", "A request cannot be sent to this business.");
            if (row.Status is ConnectionStatus.Pending or ConnectionStatus.Accepted)
                return Results.Ok(View(row, member.BusinessId, peer.DisplayName));
            if (row.Status == ConnectionStatus.Declined && row.RequestedByBusinessId == member.BusinessId)
                throw Rule("connection_declined", "This business declined the request.");
            row.Status = ConnectionStatus.Pending;
            row.RequestedByBusinessId = member.BusinessId;
            Touch(row, now);
        }

        await NotifyAsync(peer.Id, "Business connection", "A business sent a connection request.", db, now, ct);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is MySqlException { Number: 1062 })
        {
            var existing = await db.BusinessConnections.AsNoTracking().SingleOrDefaultAsync(
                x => x.BuyerBusinessId == buyer && x.SupplierBusinessId == supplier, ct);
            if (existing is null) throw;
            if (existing.BuyerBlocked || existing.SupplierBlocked || existing.Status is not (ConnectionStatus.Pending or ConnectionStatus.Accepted))
                throw Rule("connection_changed", "Refresh the connection requests and try again.");
            return Results.Ok(View(existing, member.BusinessId, peer.DisplayName));
        }

        return Results.Ok(View(row, member.BusinessId, peer.DisplayName));
    }

    private static async Task<IResult> DecideAsync(long id, DecisionInput input, ClaimsPrincipal principal,
        ICurrentBusiness current, MarketplaceDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var member = await MemberAsync(principal, current, db, ct);
        if (member?.Role != BusinessMemberRole.Owner) return Results.Forbid();
        var row = await Visible(member.BusinessId, db).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (row is null) return Results.NotFound();
        CheckVersion(row, input.ExpectedVersion);
        var requester = row.RequestedByBusinessId == member.BusinessId;
        if (row.Status != ConnectionStatus.Pending || row.BuyerBlocked || row.SupplierBlocked
            || (requester ? input.Status != ConnectionStatus.Cancelled : input.Status is not (ConnectionStatus.Accepted or ConnectionStatus.Declined)))
            throw Rule("invalid_connection_action", "That action is not available for this request.");
        var other = OtherId(row, member.BusinessId);
        if (input.Status == ConnectionStatus.Accepted && !await IsApprovedAsync(other, db, ct))
            throw Rule("connection_unavailable", "That business is no longer available.");

        var now = clock.GetUtcNow().UtcDateTime;
        row.Status = input.Status;
        Touch(row, now);
        await NotifyAsync(other, "Business connection", "Connection request " + row.Status.ToString().ToLowerInvariant() + ".", db, now, ct);
        await db.SaveChangesAsync(ct);
        return Results.Ok(await SingleViewAsync(row, member.BusinessId, db, ct));
    }

    private static async Task<IResult> BlockAsync(long id, BlockInput input, ClaimsPrincipal principal,
        ICurrentBusiness current, MarketplaceDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var member = await MemberAsync(principal, current, db, ct);
        if (member?.Role != BusinessMemberRole.Owner) return Results.Forbid();
        var row = await Visible(member.BusinessId, db).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (row is null) return Results.NotFound();
        if (input.Blocked is not { } blocked) return Results.BadRequest();
        CheckVersion(row, input.ExpectedVersion);
        var buyer = member.BusinessId == row.BuyerBusinessId;
        if (blocked != (buyer ? row.BuyerBlocked : row.SupplierBlocked))
        {
            if (buyer) row.BuyerBlocked = blocked;
            else row.SupplierBlocked = blocked;
            Touch(row, clock.GetUtcNow().UtcDateTime);
            await db.SaveChangesAsync(ct);
        }
        return Results.Ok(await SingleViewAsync(row, member.BusinessId, db, ct));
    }

    internal static Task<Participant?> MemberAsync(ClaimsPrincipal principal, ICurrentBusiness current,
        MarketplaceDbContext db, CancellationToken ct)
    {
        var id = current.RequireBusinessId();
        var user = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (user is null) return Task.FromResult<Participant?>(null);
        return (from membership in db.BusinessUsers
                join business in db.Businesses on membership.BusinessId equals business.Id
                where membership.UserId == user && business.Id == id && !business.IsDeleted
                    && business.VerificationStatus == VerificationStatus.Approved
                    && (business.BusinessType == BusinessType.Retailer || business.BusinessType == BusinessType.Manufacturer)
                select new Participant(id, business.BusinessType, membership.Role)).SingleOrDefaultAsync(ct);
    }

    internal static IQueryable<BusinessConnection> Visible(long businessId, MarketplaceDbContext db) =>
        db.BusinessConnections.Where(x => x.BuyerBusinessId == businessId || x.SupplierBusinessId == businessId);
    internal static long OtherId(BusinessConnection row, long businessId) =>
        row.BuyerBusinessId == businessId ? row.SupplierBusinessId : row.BuyerBusinessId;
    internal static bool CanMessage(BusinessConnection row) =>
        row.Status == ConnectionStatus.Accepted && !row.BuyerBlocked && !row.SupplierBlocked;
    internal static Task<bool> IsApprovedAsync(long id, MarketplaceDbContext db, CancellationToken ct) =>
        db.Businesses.AnyAsync(x => x.Id == id && !x.IsDeleted && x.VerificationStatus == VerificationStatus.Approved, ct);
    internal static void Touch(BusinessConnection row, DateTime now)
    {
        row.Version++;
        row.UpdatedAtUtc = now;
    }

    internal static async Task NotifyAsync(long businessId, string title, string message, MarketplaceDbContext db, DateTime now, CancellationToken ct)
    {
        var users = await db.BusinessUsers.Where(x => x.BusinessId == businessId).Select(x => x.UserId).ToListAsync(ct);
        db.Notifications.AddRange(users.Select(id => new Notification { UserId = id, Title = title, Message = message, CreatedAtUtc = now }));
    }

    private static async Task<ConnectionView> SingleViewAsync(BusinessConnection row, long businessId, MarketplaceDbContext db, CancellationToken ct)
    {
        var otherId = OtherId(row, businessId);
        var name = await db.Businesses.Where(x => x.Id == otherId).Select(x => x.DisplayName).SingleAsync(ct);
        return View(row, businessId, name);
    }

    private static ConnectionView View(BusinessConnection row, long businessId, string name) =>
        new(row.Id, OtherId(row, businessId), name, row.RequestedByBusinessId, row.Status,
            row.BuyerBusinessId == businessId ? row.BuyerBlocked : row.SupplierBlocked, CanMessage(row), row.Version, row.UpdatedAtUtc);

    internal static bool PageValid(int? page, int? size) =>
        (page ?? 1) is >= 1 and <= 1_000_000 && (size ?? 20) is >= 1 and <= 100;
    private static void CheckVersion(BusinessConnection row, int? version)
    {
        if (version is null or < 0) throw Rule("connection_version_required", "Provide the current connection version.", 400);
        if (version != row.Version) throw Rule("connection_changed", "Refresh the connection and try again.");
    }

    internal static RuleViolationException Rule(string code, string message, int status = 409) => new(code, message, status);
}
