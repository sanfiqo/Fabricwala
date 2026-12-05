using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;
using TextileConnect.Application.Businesses;
using TextileConnect.Application.Common;
using TextileConnect.Domain.Businesses;
using TextileConnect.Domain.Notifications;
using TextileConnect.Domain.Sampling;
using TextileConnect.Infrastructure.Persistence;

namespace TextileConnect.Api;

public static class SampleRequestEndpoints
{
    public sealed record CreateSample(long ProductId, Guid RequestKey, string? Note);
    public sealed record SupplierResponse(SampleStatus Status, int? ExpectedVersion, string? Note, string? TrackingReference);
    public sealed record BuyerDecision(SampleStatus Status, int? ExpectedVersion, string? Note);
    public sealed record Summary(long Id, long BuyerBusinessId, long SupplierBusinessId, long ProductId,
        string ProductTitle, SampleStatus Status, int Version, DateTime CreatedAtUtc, DateTime UpdatedAtUtc);
    public sealed record Event(long ActorBusinessId, SampleStatus Status, string? Note, string? TrackingReference, DateTime CreatedAtUtc);
    public sealed record Detail(Summary Request, IReadOnlyList<Event> History);

    public static void MapSampleRequestEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/sample-requests").RequireAuthorization("ApprovedBusiness");
        group.MapGet("", ListAsync).RequireAuthorization(policy => policy.RequireRole("Retailer", "Manufacturer"))
            .Produces<PagedResponse<Summary>>();
        group.MapGet("/{id:long}", GetAsync).RequireAuthorization(policy => policy.RequireRole("Retailer", "Manufacturer"))
            .Produces<Detail>();
        group.MapPost("", CreateAsync).RequireAuthorization(policy => policy.RequireRole("Retailer"))
            .Produces<Detail>(StatusCodes.Status201Created).Produces<Detail>();
        group.MapPost("/{id:long}/respond", (long id, SupplierResponse request, ICurrentBusiness current,
            MarketplaceDbContext db, TimeProvider clock, CancellationToken ct) =>
            ChangeAsync(id, request.Status, request.ExpectedVersion, request.Note, request.TrackingReference, true, current, db, clock, ct))
            .RequireAuthorization(policy => policy.RequireRole("Manufacturer")).Produces<Detail>();
        group.MapPost("/{id:long}/decisions", (long id, BuyerDecision request, ICurrentBusiness current,
            MarketplaceDbContext db, TimeProvider clock, CancellationToken ct) =>
            ChangeAsync(id, request.Status, request.ExpectedVersion, request.Note, null, false, current, db, clock, ct))
            .RequireAuthorization(policy => policy.RequireRole("Retailer")).Produces<Detail>();
    }

    private static IQueryable<SampleRequest> Visible(long businessId, MarketplaceDbContext db) =>
        db.SampleRequests.AsNoTracking().Where(x => x.BuyerBusinessId == businessId || x.SupplierBusinessId == businessId);

    private static async Task<IResult> ListAsync(SampleStatus? status, int? page, int? pageSize, ICurrentBusiness current,
        MarketplaceDbContext db, CancellationToken ct)
    {
        var number = page ?? 1;
        var size = pageSize ?? 20;
        if (number is < 1 or > 1_000_000 || size is < 1 or > 100 || status.HasValue && !Enum.IsDefined(status.Value))
            return Results.BadRequest();
        var query = Visible(current.RequireBusinessId(), db);
        if (status.HasValue) query = query.Where(x => x.Status == status);
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.UpdatedAtUtc).ThenByDescending(x => x.Id)
            .Skip((number - 1) * size).Take(size).ToListAsync(ct);
        return Results.Ok(new PagedResponse<Summary>(rows.Select(ToSummary).ToList(), total, number, size));
    }

    private static async Task<IResult> GetAsync(long id, ICurrentBusiness current, MarketplaceDbContext db, CancellationToken ct)
    {
        var row = await Visible(current.RequireBusinessId(), db).SingleOrDefaultAsync(x => x.Id == id, ct);
        return row is null ? Results.NotFound() : Results.Ok(await ReadDetailAsync(row, db, ct));
    }

    private static async Task<IResult> CreateAsync(CreateSample input, ICurrentBusiness current, MarketplaceDbContext db,
        TimeProvider clock, CancellationToken ct)
    {
        var buyer = current.RequireBusinessId();
        var note = Text(input.Note, 1000);
        if (input.RequestKey == Guid.Empty || input.ProductId <= 0)
            throw BadInput("Choose a product and provide a request key.");

        var prior = await FindRequestAsync(buyer, input.RequestKey, db, ct);
        if (prior is not null) return await ReplayAsync(prior, input.ProductId, note, db, ct);

        var product = await new CatalogueReader(db).PublicProducts.Where(p => p.Id == input.ProductId)
            .Select(p => new { p.Id, p.Title, p.SellerBusinessId }).SingleOrDefaultAsync(ct);
        if (product is null || product.SellerBusinessId == buyer) return Results.NotFound();

        var now = clock.GetUtcNow().UtcDateTime;
        var row = new SampleRequest
        {
            BuyerBusinessId = buyer, SupplierBusinessId = product.SellerBusinessId, ProductId = product.Id,
            RequestKey = input.RequestKey, ProductTitle = product.Title, Note = note, Status = SampleStatus.Requested,
            CreatedAtUtc = now, UpdatedAtUtc = now
        };
        try
        {
            db.SampleRequests.Add(row);
            await RecordAsync(row, buyer, note, null, now, db, ct);
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is MySqlException { Number: 1062 })
        {
            prior = await FindRequestAsync(buyer, input.RequestKey, db, ct);
            if (prior is null) throw;
            return await ReplayAsync(prior, input.ProductId, note, db, ct);
        }

        return Results.Created($"/api/v1/sample-requests/{row.Id}", await ReadDetailAsync(row, db, ct));
    }

    private static Task<SampleRequest?> FindRequestAsync(long buyer, Guid key, MarketplaceDbContext db, CancellationToken ct) =>
        db.SampleRequests.AsNoTracking().SingleOrDefaultAsync(x => x.BuyerBusinessId == buyer && x.RequestKey == key, ct);

    private static async Task<IResult> ReplayAsync(SampleRequest prior, long productId, string? note,
        MarketplaceDbContext db, CancellationToken ct)
    {
        if (prior.ProductId != productId || prior.Note != note)
            throw new RuleViolationException("sample_request_key_conflict", "This request key was used with different details.", 409);
        return Results.Ok(await ReadDetailAsync(prior, db, ct));
    }

    private static async Task<IResult> ChangeAsync(long id, SampleStatus next, int? expectedVersion, string? inputNote, string? inputTracking,
        bool supplier, ICurrentBusiness current, MarketplaceDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var actor = current.RequireBusinessId();
        var row = await db.SampleRequests.SingleOrDefaultAsync(x => x.Id == id
            && (supplier ? x.SupplierBusinessId == actor : x.BuyerBusinessId == actor), ct);
        if (row is null) return Results.NotFound();

        if (expectedVersion is null or < 0) throw BadInput("Provide the version of the sample request.");
        var note = Text(inputNote, 1000);
        var tracking = Text(inputTracking, 120);
        if (tracking is not null && next != SampleStatus.Dispatched)
            throw BadInput("A tracking reference can only be entered on dispatch.");
        if (next is SampleStatus.Rejected or SampleStatus.RevisionRequested && note is null)
            throw BadInput("Add a reason for rejection or revision.");

        if (row.Version != expectedVersion)
        {
            if (row.Version - 1 == expectedVersion && row.Status == next
                && await IsSameEventAsync(row.Id, actor, next, note, tracking, db, ct))
                return Results.Ok(await ReadDetailAsync(row, db, ct));
            throw new RuleViolationException("sample_version_conflict", "The request changed. Refresh it and try again.", 409);
        }

        if (!CanChange(row.Status, next, supplier))
            throw new RuleViolationException("sample_transition_not_allowed", "That action is not available at this status.", 409);

        var now = clock.GetUtcNow().UtcDateTime;
        row.Status = next;
        row.Version++;
        row.UpdatedAtUtc = now;
        await RecordAsync(row, actor, note, tracking, now, db, ct);
        await db.SaveChangesAsync(ct);
        return Results.Ok(await ReadDetailAsync(row, db, ct));
    }

    private static bool CanChange(SampleStatus previous, SampleStatus next, bool supplier) => (supplier, previous, next) switch
    {
        (true, SampleStatus.Requested or SampleStatus.RevisionRequested, SampleStatus.Accepted or SampleStatus.Rejected) => true,
        (true, SampleStatus.Accepted, SampleStatus.Dispatched) => true,
        (false, SampleStatus.Dispatched, SampleStatus.Approved or SampleStatus.RevisionRequested) => true,
        (false, SampleStatus.Requested or SampleStatus.Accepted or SampleStatus.RevisionRequested, SampleStatus.Cancelled) => true,
        _ => false
    };

    private static async Task<bool> IsSameEventAsync(long id, long actor, SampleStatus status, string? note, string? tracking,
        MarketplaceDbContext db, CancellationToken ct)
    {
        var latest = await db.SampleRequestEvents.AsNoTracking().Where(x => x.SampleRequestId == id)
            .OrderByDescending(x => x.Id).FirstOrDefaultAsync(ct);
        return latest is not null && latest.ActorBusinessId == actor && latest.Status == status
            && latest.Note == note && latest.TrackingReference == tracking;
    }

    private static async Task RecordAsync(SampleRequest row, long actor, string? note, string? tracking, DateTime now,
        MarketplaceDbContext db, CancellationToken ct)
    {
        db.SampleRequestEvents.Add(new SampleRequestEvent
        {
            SampleRequest = row, ActorBusinessId = actor, Status = row.Status, Note = note, TrackingReference = tracking,
            CreatedAtUtc = now, UpdatedAtUtc = now
        });
        var recipient = actor == row.BuyerBusinessId ? row.SupplierBusinessId : row.BuyerBusinessId;
        var users = await db.BusinessUsers.Where(x => x.BusinessId == recipient).Select(x => x.UserId).ToListAsync(ct);
        var message = row.Status == SampleStatus.RevisionRequested ? "Revision requested" : row.Status.ToString();
        db.Notifications.AddRange(users.Select(userId => new Notification
        {
            UserId = userId, Title = "Sample request", Message = message + ": " + row.ProductTitle, CreatedAtUtc = now
        }));
    }

    private static async Task<Detail> ReadDetailAsync(SampleRequest row, MarketplaceDbContext db, CancellationToken ct) =>
        new(ToSummary(row), await db.SampleRequestEvents.AsNoTracking().Where(x => x.SampleRequestId == row.Id)
            .OrderBy(x => x.Id).Select(x => new Event(x.ActorBusinessId, x.Status, x.Note, x.TrackingReference, x.CreatedAtUtc)).ToListAsync(ct));

    private static Summary ToSummary(SampleRequest row) => new(row.Id, row.BuyerBusinessId, row.SupplierBusinessId,
        row.ProductId, row.ProductTitle, row.Status, row.Version, row.CreatedAtUtc, row.UpdatedAtUtc);

    private static string? Text(string? value, int maxLength)
    {
        var text = value?.Trim();
        if (text?.Length > maxLength) throw BadInput($"Enter at most {maxLength} characters.");
        return string.IsNullOrEmpty(text) ? null : text;
    }

    private static RuleViolationException BadInput(string message) => new("sample_invalid_input", message, 400);
}
