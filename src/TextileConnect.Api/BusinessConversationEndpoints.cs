using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;
using TextileConnect.Application.Businesses;
using TextileConnect.Application.Common;
using TextileConnect.Application.Features;
using TextileConnect.Domain.Network;
using TextileConnect.Infrastructure.Persistence;
using static TextileConnect.Api.BusinessConnectionEndpoints;

namespace TextileConnect.Api;

public static class BusinessConversationEndpoints
{
    public sealed record InboxRow(long ConnectionId, long OtherBusinessId, string OtherBusiness,
        bool Blocked, int UnreadCount, DateTime UpdatedAtUtc);
    public sealed record MessageView(long Id, long SenderBusinessId, string? Body, bool Hidden, DateTime CreatedAtUtc);
    public sealed record MessageInput(Guid RequestKey, string? Body);
    public sealed record ReadCursor(long ThroughMessageId);
    public sealed record ReportInput(long MessageId, string? Reason);
    public sealed record ReportReceipt(long Id, MessageReportStatus Status);
    public sealed record AdminReport(long Id, long ConnectionId, long MessageId, long SenderBusinessId, long ReporterBusinessId,
        string Message, string Reason, MessageReportStatus Status, string? ReviewNote, DateTime CreatedAtUtc);
    public sealed record ReviewInput(MessageReportStatus Decision, string? Note);

    public static void MapBusinessConversationEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/conversations").RequireAuthorization("ApprovedBusiness")
            .RequireAuthorization(policy => policy.RequireRole("Retailer", "Manufacturer")).RequireRateLimiting("search")
            .RequireFeature(Feature.BusinessNetwork);
        group.MapGet("", InboxAsync).Produces<PagedResponse<InboxRow>>();
        group.MapGet("/{id:long}/messages", ListAsync).Produces<PagedResponse<MessageView>>();
        group.MapPost("/{id:long}/messages", SendAsync).Produces<MessageView>();
        group.MapPut("/{id:long}/read", ReadAsync).Produces(StatusCodes.Status204NoContent);
        group.MapPost("/{id:long}/reports", ReportAsync).Produces<ReportReceipt>();

        var admin = app.MapGroup("/api/v1/admin/conversation-reports").RequireAuthorization(policy => policy.RequireRole("Admin"));
        admin.MapGet("", AdminListAsync).Produces<PagedResponse<AdminReport>>();
        admin.MapPut("/{id:long}/review", ReviewAsync).Produces<ReportReceipt>();
    }

    private static async Task<IResult> InboxAsync(int? page, int? pageSize, ClaimsPrincipal principal,
        ICurrentBusiness current, MarketplaceDbContext db, CancellationToken ct)
    {
        var member = await MemberAsync(principal, current, db, ct);
        if (member is null) return Results.Forbid();
        if (!PageValid(page, pageSize)) return Results.BadRequest();
        var business = member.BusinessId;
        var number = page ?? 1;
        var size = pageSize ?? 20;
        var query = Accepted(business, db).AsNoTracking();
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.UpdatedAtUtc).ThenByDescending(x => x.Id)
            .Skip((number - 1) * size).Take(size)
            .Select(x => new
            {
                x.Id, PeerId = x.BuyerBusinessId == business ? x.SupplierBusinessId : x.BuyerBusinessId,
                Blocked = x.BuyerBlocked || x.SupplierBlocked, x.UpdatedAtUtc,
                Unread = db.BusinessMessages.Count(m => m.BusinessConnectionId == x.Id && m.SenderBusinessId != business
                    && !m.Hidden && m.Id > (x.BuyerBusinessId == business ? x.BuyerReadThroughId : x.SupplierReadThroughId))
            }).ToListAsync(ct);
        var ids = rows.Select(x => x.PeerId).Distinct().ToArray();
        var names = await db.Businesses.AsNoTracking().Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.DisplayName, ct);
        return Results.Ok(new PagedResponse<InboxRow>(rows.Select(x => new InboxRow(x.Id, x.PeerId,
            names.GetValueOrDefault(x.PeerId) ?? string.Empty, x.Blocked, x.Unread, x.UpdatedAtUtc)).ToList(), total, number, size));
    }

    private static async Task<IResult> ListAsync(long id, int? page, int? pageSize, ClaimsPrincipal principal,
        ICurrentBusiness current, MarketplaceDbContext db, CancellationToken ct)
    {
        var member = await MemberAsync(principal, current, db, ct);
        if (member is null) return Results.Forbid();
        if (!PageValid(page, pageSize)) return Results.BadRequest();
        if (!await Accepted(member.BusinessId, db).AnyAsync(x => x.Id == id, ct)) return Results.NotFound();

        var query = db.BusinessMessages.AsNoTracking().Where(x => x.BusinessConnectionId == id);
        var number = page ?? 1;
        var size = pageSize ?? 20;
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.Id).Skip((number - 1) * size).Take(size).ToListAsync(ct);
        return Results.Ok(new PagedResponse<MessageView>(rows.Select(View).ToList(), total, number, size));
    }

    private static async Task<IResult> SendAsync(long id, MessageInput input, ClaimsPrincipal principal,
        ICurrentBusiness current, MarketplaceDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var member = await MemberAsync(principal, current, db, ct);
        if (member is null) return Results.Forbid();
        var row = await Accepted(member.BusinessId, db).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (row is null) return Results.NotFound();

        var body = input.Body?.Trim();
        if (input.RequestKey == Guid.Empty || string.IsNullOrWhiteSpace(body) || body.Length > 2000)
            throw Rule("invalid_conversation_message", "Enter up to 2000 characters and a request key.", 400);
        var prior = await FindMessageAsync(id, member.BusinessId, input.RequestKey, db, ct);
        if (prior is not null) return Replay(prior, body);
        var peer = OtherId(row, member.BusinessId);
        if (!CanMessage(row) || !await IsApprovedAsync(peer, db, ct))
            throw Rule("conversation_unavailable", "Messages cannot be sent to this conversation.");

        var now = clock.GetUtcNow().UtcDateTime;
        var message = new BusinessMessage { BusinessConnectionId = id, SenderBusinessId = member.BusinessId,
            RequestKey = input.RequestKey, Body = body, CreatedAtUtc = now, UpdatedAtUtc = now };
        Touch(row, now);
        db.BusinessMessages.Add(message);
        await NotifyAsync(peer, "New business message", "You received a message in your inbox.", db, now, ct);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || ex.InnerException is MySqlException { Number: 1062 })
        {
            prior = await FindMessageAsync(id, member.BusinessId, input.RequestKey, db, ct);
            if (prior is not null) return Replay(prior, body);
            if (ex is not DbUpdateConcurrencyException) throw;
            throw Rule("conversation_changed", "Refresh the conversation before sending again.");
        }
        return Results.Ok(View(message));
    }

    private static async Task<IResult> ReadAsync(long id, ReadCursor input, ClaimsPrincipal principal, ICurrentBusiness current,
        MarketplaceDbContext db, CancellationToken ct)
    {
        var member = await MemberAsync(principal, current, db, ct);
        if (member is null) return Results.Forbid();
        var row = await Accepted(member.BusinessId, db).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (row is null) return Results.NotFound();
        if (input.ThroughMessageId <= 0) return Results.BadRequest();
        if (!await db.BusinessMessages.AnyAsync(x => x.BusinessConnectionId == id && x.Id == input.ThroughMessageId, ct))
            return Results.NotFound();

        var buyer = member.BusinessId == row.BuyerBusinessId;
        if (input.ThroughMessageId > (buyer ? row.BuyerReadThroughId : row.SupplierReadThroughId))
        {
            if (buyer) row.BuyerReadThroughId = input.ThroughMessageId;
            else row.SupplierReadThroughId = input.ThroughMessageId;
            await db.SaveChangesAsync(ct);
        }
        return Results.NoContent();
    }

    private static async Task<IResult> ReportAsync(long id, ReportInput input, ClaimsPrincipal principal,
        ICurrentBusiness current, MarketplaceDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var member = await MemberAsync(principal, current, db, ct);
        if (member is null) return Results.Forbid();
        if (!await Accepted(member.BusinessId, db).AnyAsync(x => x.Id == id, ct)) return Results.NotFound();
        var reason = input.Reason?.Trim();
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 1000)
            throw Rule("invalid_message_report", "Enter a reason between 1 and 1000 characters.", 400);
        if (!await db.BusinessMessages.AnyAsync(x => x.Id == input.MessageId && x.BusinessConnectionId == id
            && x.SenderBusinessId != member.BusinessId, ct)) return Results.NotFound();

        var prior = await FindReportAsync(input.MessageId, member.BusinessId, db, ct);
        if (prior is not null) return Results.Ok(new ReportReceipt(prior.Id, prior.Status));
        var now = clock.GetUtcNow().UtcDateTime;
        var report = new BusinessMessageReport { BusinessMessageId = input.MessageId, ReporterBusinessId = member.BusinessId,
            Reason = reason, CreatedAtUtc = now, UpdatedAtUtc = now };
        db.BusinessMessageReports.Add(report);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is MySqlException { Number: 1062 })
        {
            prior = await FindReportAsync(input.MessageId, member.BusinessId, db, ct);
            if (prior is null) throw;
            return Results.Ok(new ReportReceipt(prior.Id, prior.Status));
        }
        return Results.Ok(new ReportReceipt(report.Id, report.Status));
    }

    private static async Task<IResult> AdminListAsync(MessageReportStatus? status, int? page, int? pageSize,
        MarketplaceDbContext db, CancellationToken ct)
    {
        if (!PageValid(page, pageSize) || status.HasValue && !Enum.IsDefined(status.Value)) return Results.BadRequest();
        var filter = status ?? MessageReportStatus.Open;
        var query = from report in db.BusinessMessageReports.AsNoTracking()
                    join message in db.BusinessMessages.AsNoTracking() on report.BusinessMessageId equals message.Id
                    where report.Status == filter
                    select new AdminReport(report.Id, message.BusinessConnectionId, message.Id, message.SenderBusinessId,
                        report.ReporterBusinessId, message.Body, report.Reason, report.Status, report.ReviewNote, report.CreatedAtUtc);
        var number = page ?? 1;
        var size = pageSize ?? 20;
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.Id).Skip((number - 1) * size).Take(size).ToListAsync(ct);
        return Results.Ok(new PagedResponse<AdminReport>(rows, total, number, size));
    }

    private static async Task<IResult> ReviewAsync(long id, ReviewInput input, ClaimsPrincipal principal, MarketplaceDbContext db,
        TimeProvider clock, IAuditTrail audit, CancellationToken ct)
    {
        var admin = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (admin is null) return Results.Forbid();
        var note = input.Note?.Trim();
        if (input.Decision is not (MessageReportStatus.Dismissed or MessageReportStatus.MessageHidden)
            || string.IsNullOrWhiteSpace(note) || note.Length > 1000) return Results.BadRequest();
        var report = await db.BusinessMessageReports.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (report is null) return Results.NotFound();
        if (report.Status != MessageReportStatus.Open)
            throw Rule("message_report_reviewed", "This report has already been reviewed.");

        var now = clock.GetUtcNow().UtcDateTime;
        if (input.Decision == MessageReportStatus.MessageHidden)
        {
            var message = await db.BusinessMessages.SingleAsync(x => x.Id == report.BusinessMessageId, ct);
            message.Hidden = true;
            message.UpdatedAtUtc = now;
        }
        report.Status = input.Decision;
        report.ReviewNote = note;
        report.ReviewedByUserId = admin;
        report.UpdatedAtUtc = now;
        audit.Record("conversation.report_reviewed", nameof(BusinessMessageReport), report.Id, input.Decision.ToString());
        await db.SaveChangesAsync(ct);
        return Results.Ok(new ReportReceipt(report.Id, report.Status));
    }

    private static IQueryable<BusinessConnection> Accepted(long business, MarketplaceDbContext db) =>
        Visible(business, db).Where(x => x.Status == ConnectionStatus.Accepted);

    private static Task<BusinessMessage?> FindMessageAsync(long id, long sender, Guid key, MarketplaceDbContext db, CancellationToken ct) =>
        db.BusinessMessages.AsNoTracking().SingleOrDefaultAsync(x => x.BusinessConnectionId == id
            && x.SenderBusinessId == sender && x.RequestKey == key, ct);

    private static Task<BusinessMessageReport?> FindReportAsync(long id, long reporter, MarketplaceDbContext db, CancellationToken ct) =>
        db.BusinessMessageReports.AsNoTracking().SingleOrDefaultAsync(x => x.BusinessMessageId == id && x.ReporterBusinessId == reporter, ct);

    private static IResult Replay(BusinessMessage prior, string body)
    {
        if (prior.Body != body) throw Rule("conversation_message_key_conflict", "This request key was used for a different message.");
        return Results.Ok(View(prior));
    }
    private static MessageView View(BusinessMessage row) =>
        new(row.Id, row.SenderBusinessId, row.Hidden ? null : row.Body, row.Hidden, row.CreatedAtUtc);
}
