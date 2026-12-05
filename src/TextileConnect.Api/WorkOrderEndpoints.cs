using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Sanfiqo.Identity;
using TextileConnect.Application.Businesses;
using TextileConnect.Application.Common;
using TextileConnect.Domain.Businesses;
using TextileConnect.Domain.Workspaces;
using TextileConnect.Infrastructure.Persistence;

namespace TextileConnect.Api;

public static class WorkOrderEndpoints
{
    public sealed record CreateWorkOrder(string? Title, int TargetQuantity, string? Note);
    public sealed record AssignWorkOrder(string? UserId, int? ExpectedVersion);
    public sealed record StageInput(WorkOrderStage Stage, int? ExpectedVersion, string? Note);
    public sealed record WorkOrderView(long Id, string Title, string? Note, int TargetQuantity, string? AssignedUserId,
        WorkOrderStage Stage, int Version, DateTime CreatedAtUtc, DateTime UpdatedAtUtc);
    public sealed record WorkOrderHistory(WorkOrderStage Stage, string ActorUserId, string? Note, DateTime CreatedAtUtc);
    public sealed record WorkOrderDetail(WorkOrderView Order, IReadOnlyList<WorkOrderHistory> History);
    public sealed record WorkOrderAssignee(string UserId, string DisplayName);
    internal sealed record WorkspaceMember(long BusinessId, string UserId, BusinessMemberRole Role);

    public static void MapWorkOrderEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/work-orders").RequireAuthorization("ApprovedBusiness")
            .RequireAuthorization(policy => policy.RequireRole("Retailer", "Manufacturer"));
        group.MapGet("", ListAsync).Produces<PagedResponse<WorkOrderView>>();
        group.MapGet("/assignees", AssigneesAsync).Produces<WorkOrderAssignee[]>();
        group.MapGet("/{id:long}", GetAsync).Produces<WorkOrderDetail>();
        group.MapPost("", CreateAsync).Produces<WorkOrderDetail>(StatusCodes.Status201Created);
        group.MapPut("/{id:long}/assignment", AssignAsync).Produces<WorkOrderDetail>();
        group.MapPost("/{id:long}/stage-events", ChangeStageAsync).Produces<WorkOrderDetail>();
    }

    private static async Task<IResult> ListAsync(WorkOrderStage? stage, int? page, int? pageSize, ClaimsPrincipal principal,
        ICurrentBusiness current, MarketplaceDbContext db, CancellationToken ct)
    {
        var member = await MemberAsync(principal, current, db, ct);
        if (member is null) return Results.Forbid();
        var number = page ?? 1;
        var size = pageSize ?? 20;
        if (number is < 1 or > 1_000_000 || size is < 1 or > 100 || stage.HasValue && !Enum.IsDefined(stage.Value))
            return Results.BadRequest();

        var query = db.WorkOrders.AsNoTracking().Where(x => x.BusinessId == member.BusinessId);
        if (stage.HasValue) query = query.Where(x => x.Stage == stage);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(x => x.UpdatedAtUtc).ThenByDescending(x => x.Id)
            .Skip((number - 1) * size).Take(size).ToListAsync(ct);
        return Results.Ok(new PagedResponse<WorkOrderView>(items.Select(View).ToList(), total, number, size));
    }

    private static async Task<IResult> AssigneesAsync(ClaimsPrincipal principal, ICurrentBusiness current,
        MarketplaceDbContext db, UserManager<ApplicationUser> users, CancellationToken ct)
    {
        var member = await MemberAsync(principal, current, db, ct);
        if (member?.Role != BusinessMemberRole.Owner) return Results.Forbid();
        var ids = await db.BusinessUsers.Where(x => x.BusinessId == member.BusinessId).Select(x => x.UserId).ToListAsync(ct);
        var people = await users.Users.AsNoTracking().Where(x => ids.Contains(x.Id) && x.IsActive)
            .OrderBy(x => x.FullName).ThenBy(x => x.Id)
            .Select(x => new WorkOrderAssignee(x.Id, x.FullName ?? "Team member")).ToListAsync(ct);
        return Results.Ok(people);
    }

    private static async Task<IResult> GetAsync(long id, ClaimsPrincipal principal, ICurrentBusiness current,
        MarketplaceDbContext db, CancellationToken ct)
    {
        var member = await MemberAsync(principal, current, db, ct);
        if (member is null) return Results.Forbid();
        var row = await db.WorkOrders.AsNoTracking().SingleOrDefaultAsync(x => x.BusinessId == member.BusinessId && x.Id == id, ct);
        return row is null ? Results.NotFound() : Results.Ok(await DetailAsync(row, db, ct));
    }

    private static async Task<IResult> CreateAsync(CreateWorkOrder input, ClaimsPrincipal principal, ICurrentBusiness current,
        MarketplaceDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var member = await MemberAsync(principal, current, db, ct);
        if (member?.Role != BusinessMemberRole.Owner) return Results.Forbid();
        var title = input.Title?.Trim();
        if (string.IsNullOrWhiteSpace(title) || title.Length > 120 || input.TargetQuantity is < 1 or > 1_000_000)
            throw new RuleViolationException("invalid_work_order", "Enter a title and a target quantity between 1 and 1,000,000.", 400);
        var now = clock.GetUtcNow().UtcDateTime;
        var row = new WorkOrder
        {
            BusinessId = member.BusinessId, Title = title, Note = Note(input.Note), TargetQuantity = input.TargetQuantity,
            Stage = WorkOrderStage.Planned, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        db.WorkOrders.Add(row);
        Record(row, member.UserId, null, now, db);
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/v1/work-orders/{row.Id}", await DetailAsync(row, db, ct));
    }

    private static async Task<IResult> AssignAsync(long id, AssignWorkOrder input, ClaimsPrincipal principal,
        ICurrentBusiness current, MarketplaceDbContext db, UserManager<ApplicationUser> users, TimeProvider clock, CancellationToken ct)
    {
        var member = await MemberAsync(principal, current, db, ct);
        if (member?.Role != BusinessMemberRole.Owner) return Results.Forbid();
        var row = await FindAsync(id, member, db, ct);
        if (row is null) return Results.NotFound();

        CheckVersion(row, input.ExpectedVersion);
        if (row.Stage is WorkOrderStage.Completed or WorkOrderStage.Cancelled)
            throw new RuleViolationException("work_order_closed", "A closed work order cannot be reassigned.", 409);

        var assignee = input.UserId?.Trim();
        if (assignee is not null && (assignee.Length == 0 || assignee.Length > 255
            || !await db.BusinessUsers.AnyAsync(x => x.BusinessId == member.BusinessId && x.UserId == assignee, ct)
            || !await users.Users.AnyAsync(x => x.Id == assignee && x.IsActive, ct)))
            throw new RuleViolationException("invalid_assignee", "Choose an active member of this business.", 400);

        if (row.AssignedUserId != assignee)
        {
            row.AssignedUserId = assignee;
            row.Version++;
            row.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
            await db.SaveChangesAsync(ct);
        }
        return Results.Ok(await DetailAsync(row, db, ct));
    }

    private static async Task<IResult> ChangeStageAsync(long id, StageInput input, ClaimsPrincipal principal,
        ICurrentBusiness current, MarketplaceDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var member = await MemberAsync(principal, current, db, ct);
        if (member is null) return Results.Forbid();
        var row = await FindAsync(id, member, db, ct);
        if (row is null) return Results.NotFound();
        if (member.Role != BusinessMemberRole.Owner
            && (row.AssignedUserId != member.UserId || input.Stage == WorkOrderStage.Cancelled))
            return Results.Forbid();

        CheckVersion(row, input.ExpectedVersion);
        if (!CanMove(row.Stage, input.Stage))
            throw new RuleViolationException("invalid_work_order_stage", "That stage change is unavailable.", 409);

        var note = Note(input.Note);
        var rework = row.Stage == WorkOrderStage.QualityCheck && input.Stage == WorkOrderStage.InProduction;
        if ((rework || input.Stage == WorkOrderStage.Cancelled) && note is null)
            throw new RuleViolationException("work_order_reason_required", "Add a reason for rework or cancellation.", 400);

        var now = clock.GetUtcNow().UtcDateTime;
        row.Stage = input.Stage;
        row.Version++;
        row.UpdatedAtUtc = now;
        Record(row, member.UserId, note, now, db);
        await db.SaveChangesAsync(ct);
        return Results.Ok(await DetailAsync(row, db, ct));
    }

    private static bool CanMove(WorkOrderStage from, WorkOrderStage to) => (from, to) switch
    {
        (WorkOrderStage.Planned, WorkOrderStage.InProduction or WorkOrderStage.Cancelled) => true,
        (WorkOrderStage.InProduction, WorkOrderStage.QualityCheck or WorkOrderStage.Cancelled) => true,
        (WorkOrderStage.QualityCheck, WorkOrderStage.InProduction or WorkOrderStage.Completed or WorkOrderStage.Cancelled) => true,
        _ => false
    };

    internal static Task<WorkspaceMember?> MemberAsync(ClaimsPrincipal principal, ICurrentBusiness current,
        MarketplaceDbContext db, CancellationToken ct, bool productionOnly = true)
    {
        var businessId = current.RequireBusinessId();
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is null) return Task.FromResult<WorkspaceMember?>(null);
        return (from member in db.BusinessUsers
                join business in db.Businesses on member.BusinessId equals business.Id
                where member.UserId == userId && business.Id == businessId && !business.IsDeleted
                    && business.VerificationStatus == VerificationStatus.Approved
                    && (!productionOnly || business.BusinessKind == BusinessKind.TextileMill || business.BusinessKind == BusinessKind.Manufacturer
                        || business.BusinessKind == BusinessKind.Tailor || business.BusinessKind == BusinessKind.GarmentFactory
                        || business.BusinessKind == null && business.BusinessType == BusinessType.Manufacturer)
                select new WorkspaceMember(business.Id, member.UserId, member.Role)).SingleOrDefaultAsync(ct);
    }

    private static Task<WorkOrder?> FindAsync(long id, WorkspaceMember member, MarketplaceDbContext db, CancellationToken ct) =>
        db.WorkOrders.SingleOrDefaultAsync(x => x.Id == id && x.BusinessId == member.BusinessId, ct);

    private static void CheckVersion(WorkOrder row, int? version)
    {
        if (version is null or < 0)
            throw new RuleViolationException("work_order_version_required", "Provide the current work order version.", 400);
        if (row.Version != version)
            throw new RuleViolationException("work_order_changed", "Refresh the work order and try again.", 409);
    }

    private static string? Note(string? value)
    {
        var text = value?.Trim();
        if (text?.Length > 2000)
            throw new RuleViolationException("invalid_work_order_note", "Keep the note within 2000 characters.", 400);
        return string.IsNullOrEmpty(text) ? null : text;
    }

    private static void Record(WorkOrder row, string userId, string? note, DateTime now, MarketplaceDbContext db) =>
        db.WorkOrderEvents.Add(new WorkOrderEvent
        {
            WorkOrder = row, Stage = row.Stage, ActorUserId = userId, Note = note, CreatedAtUtc = now, UpdatedAtUtc = now
        });

    private static WorkOrderView View(WorkOrder row) =>
        new(row.Id, row.Title, row.Note, row.TargetQuantity, row.AssignedUserId, row.Stage, row.Version, row.CreatedAtUtc, row.UpdatedAtUtc);

    private static async Task<WorkOrderDetail> DetailAsync(WorkOrder row, MarketplaceDbContext db, CancellationToken ct) =>
        new(View(row), await db.WorkOrderEvents.AsNoTracking().Where(x => x.WorkOrderId == row.Id)
            .OrderBy(x => x.Id).Select(x => new WorkOrderHistory(x.Stage, x.ActorUserId, x.Note, x.CreatedAtUtc)).ToListAsync(ct));
}
