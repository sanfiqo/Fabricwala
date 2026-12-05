using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using TextileConnect.Application.Businesses;
using TextileConnect.Application.Common;
using TextileConnect.Domain.Workspaces;
using TextileConnect.Infrastructure.Persistence;

namespace TextileConnect.Api;

public static class ProjectNoteEndpoints
{
    public sealed record NoteInput(ProjectNoteKind Kind, string? Title, string? Body);
    public sealed record NoteEdit(NoteInput Note, int? ExpectedVersion);
    public sealed record NoteView(long Id, ProjectNoteKind Kind, string Title, string Body, int Version,
        DateTime CreatedAtUtc, DateTime UpdatedAtUtc);

    public static void MapProjectNoteEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/project-notes").RequireAuthorization("ApprovedBusiness")
            .RequireAuthorization(policy => policy.RequireRole("Retailer", "Manufacturer"));
        group.MapGet("", ListAsync).Produces<PagedResponse<NoteView>>();
        group.MapGet("/{id:long}", GetAsync).Produces<NoteView>();
        group.MapPost("", CreateAsync).Produces<NoteView>(StatusCodes.Status201Created);
        group.MapPut("/{id:long}", EditAsync).Produces<NoteView>();
        group.MapDelete("/{id:long}", DeleteAsync).Produces(StatusCodes.Status204NoContent);
    }

    private static async Task<IResult> ListAsync(ProjectNoteKind? kind, int? page, int? pageSize, ClaimsPrincipal principal,
        ICurrentBusiness current, MarketplaceDbContext db, CancellationToken ct)
    {
        var number = page ?? 1;
        var size = pageSize ?? 20;
        if (number is < 1 or > 1_000_000 || size is < 1 or > 100 || kind.HasValue && !Enum.IsDefined(kind.Value))
            return Results.BadRequest();
        var query = Mine(principal, current, db).AsNoTracking();
        if (kind.HasValue) query = query.Where(x => x.Kind == kind);
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.UpdatedAtUtc).ThenByDescending(x => x.Id)
            .Skip((number - 1) * size).Take(size).ToListAsync(ct);
        return Results.Ok(new PagedResponse<NoteView>(rows.Select(View).ToList(), total, number, size));
    }

    private static async Task<IResult> GetAsync(long id, ClaimsPrincipal principal, ICurrentBusiness current,
        MarketplaceDbContext db, CancellationToken ct)
    {
        var row = await Mine(principal, current, db).AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        return row is null ? Results.NotFound() : Results.Ok(View(row));
    }

    private static async Task<IResult> CreateAsync(NoteInput input, ClaimsPrincipal principal, ICurrentBusiness current,
        MarketplaceDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var (title, body) = Validate(input);
        var now = clock.GetUtcNow().UtcDateTime;
        var row = new ProjectNote
        {
            BusinessId = current.RequireBusinessId(), AuthorUserId = UserId(principal),
            Kind = input.Kind, Title = title, Body = body, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        db.ProjectNotes.Add(row);
        await db.SaveChangesAsync(ct);
        return Results.Created($"/api/v1/project-notes/{row.Id}", View(row));
    }

    private static async Task<IResult> EditAsync(long id, NoteEdit input, ClaimsPrincipal principal, ICurrentBusiness current,
        MarketplaceDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var row = await Mine(principal, current, db).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (row is null) return Results.NotFound();
        if (input.Note is null || input.ExpectedVersion is null or < 0)
            return Results.BadRequest();
        if (row.Version != input.ExpectedVersion)
            throw new RuleViolationException("project_note_changed", "Refresh the project note and try again.", 409);

        var (title, body) = Validate(input.Note);
        row.Kind = input.Note.Kind;
        row.Title = title;
        row.Body = body;
        row.Version++;
        row.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);
        return Results.Ok(View(row));
    }

    private static async Task<IResult> DeleteAsync(long id, int? expectedVersion, ClaimsPrincipal principal, ICurrentBusiness current,
        MarketplaceDbContext db, CancellationToken ct)
    {
        var row = await Mine(principal, current, db).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (row is null) return Results.NoContent();
        if (expectedVersion is null or < 0) return Results.BadRequest();
        if (row.Version != expectedVersion)
            throw new RuleViolationException("project_note_changed", "Refresh the project note and try again.", 409);
        db.ProjectNotes.Remove(row);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static string UserId(ClaimsPrincipal principal) =>
        principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? throw new UnauthorizedAccessException();

    private static IQueryable<ProjectNote> Mine(ClaimsPrincipal principal, ICurrentBusiness current, MarketplaceDbContext db)
    {
        var businessId = current.RequireBusinessId();
        var userId = UserId(principal);
        return db.ProjectNotes.Where(x => x.BusinessId == businessId && x.AuthorUserId == userId);
    }

    private static (string Title, string Body) Validate(NoteInput input)
    {
        var title = input.Title?.Trim();
        var body = input.Body?.Trim();
        if (!Enum.IsDefined(input.Kind) || string.IsNullOrWhiteSpace(title) || title.Length > 120
            || string.IsNullOrWhiteSpace(body) || body.Length > 6000)
            throw new RuleViolationException("invalid_project_note", "Enter a supported note kind, title and note text.", 400);
        return (title, body);
    }

    private static NoteView View(ProjectNote row) =>
        new(row.Id, row.Kind, row.Title, row.Body, row.Version, row.CreatedAtUtc, row.UpdatedAtUtc);
}
