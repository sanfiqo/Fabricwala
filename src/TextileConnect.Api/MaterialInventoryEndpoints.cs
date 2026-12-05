using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;
using TextileConnect.Application.Businesses;
using TextileConnect.Application.Common;
using TextileConnect.Domain.Businesses;
using TextileConnect.Domain.Catalogue;
using TextileConnect.Domain.Inventory;
using TextileConnect.Domain.Workspaces;
using TextileConnect.Infrastructure.Persistence;

namespace TextileConnect.Api;

public static class MaterialInventoryEndpoints
{
    public sealed record NewMaterial(string? Sku, string? Name, ProductUnit? Unit);
    public sealed record Stock(long Id, string Sku, string Name, ProductUnit Unit, decimal OnHand, int Version, DateTime UpdatedAtUtc);
    public sealed record MovementInput(long MaterialId, decimal? Quantity, int? ExpectedMaterialVersion, Guid RequestKey, string? Note);
    public sealed record ConsumptionInput(long MaterialId, decimal? Quantity, int? ExpectedMaterialVersion,
        int? ExpectedWorkOrderVersion, Guid RequestKey, string? Note);
    public sealed record Movement(long Id, long MaterialId, long? WorkOrderId, MaterialMovementKind Kind, decimal InputQuantity,
        decimal Delta, decimal BalanceAfter, int MaterialVersionAfter, int? WorkOrderVersionAfter, string ActorUserId, string? Note, DateTime CreatedAtUtc);

    private const decimal MaximumBalance = 1_000_000_000m;

    public static void MapMaterialInventoryEndpoints(this WebApplication app)
    {
        var inventory = app.MapGroup("/api/v1/inventory").RequireAuthorization("ApprovedBusiness")
            .RequireAuthorization(policy => policy.RequireRole("Retailer", "Manufacturer"));
        inventory.MapGet("/stock", ListStockAsync).Produces<PagedResponse<Stock>>();
        inventory.MapGet("/stock/{id:long}", GetStockAsync).Produces<Stock>();
        inventory.MapPost("/stock", CreateStockAsync).Produces<Stock>(StatusCodes.Status201Created);
        inventory.MapGet("/movements", ListMovementsAsync).Produces<PagedResponse<Movement>>();
        inventory.MapPost("/movements", (MovementInput input, ClaimsPrincipal principal, ICurrentBusiness current,
            MarketplaceDbContext db, TimeProvider clock, CancellationToken ct) =>
            RecordAsync(MaterialMovementKind.Receipt, input, null, null, principal, current, db, clock, ct)).Produces<Movement>();
        inventory.MapPost("/adjustments", (MovementInput input, ClaimsPrincipal principal, ICurrentBusiness current,
            MarketplaceDbContext db, TimeProvider clock, CancellationToken ct) =>
            RecordAsync(MaterialMovementKind.Adjustment, input, null, null, principal, current, db, clock, ct)).Produces<Movement>();

        var consumption = app.MapGroup("/api/v1/work-orders/{id:long}/consumption").RequireAuthorization("ApprovedBusiness")
            .RequireAuthorization(policy => policy.RequireRole("Retailer", "Manufacturer"));
        consumption.MapGet("", ListConsumptionAsync).Produces<PagedResponse<Movement>>();
        consumption.MapPost("", (long id, ConsumptionInput input, ClaimsPrincipal principal, ICurrentBusiness current,
            MarketplaceDbContext db, TimeProvider clock, CancellationToken ct) =>
            RecordAsync(MaterialMovementKind.Consumption,
                new MovementInput(input.MaterialId, input.Quantity, input.ExpectedMaterialVersion, input.RequestKey, input.Note),
                id, input.ExpectedWorkOrderVersion, principal, current, db, clock, ct)).Produces<Movement>();
    }

    private static async Task<IResult> ListStockAsync(string? q, int? page, int? pageSize, ClaimsPrincipal principal,
        ICurrentBusiness current, MarketplaceDbContext db, CancellationToken ct)
    {
        var member = await WorkOrderEndpoints.MemberAsync(principal, current, db, ct, productionOnly: false);
        if (member is null) return Results.Forbid();
        var term = q?.Trim();
        if (term?.Length > 100 || !ValidPage(page, pageSize)) return Results.BadRequest();

        var query = db.RawMaterials.AsNoTracking().Where(x => x.BusinessId == member.BusinessId);
        if (!string.IsNullOrEmpty(term)) query = query.Where(x => x.Sku.Contains(term) || x.Name.Contains(term));
        var number = page ?? 1;
        var size = pageSize ?? 20;
        var total = await query.CountAsync(ct);
        var rows = await query.OrderBy(x => x.Sku).ThenBy(x => x.Id).Skip((number - 1) * size).Take(size).ToListAsync(ct);
        return Results.Ok(new PagedResponse<Stock>(rows.Select(StockView).ToList(), total, number, size));
    }

    private static async Task<IResult> GetStockAsync(long id, ClaimsPrincipal principal, ICurrentBusiness current,
        MarketplaceDbContext db, CancellationToken ct)
    {
        var member = await WorkOrderEndpoints.MemberAsync(principal, current, db, ct, productionOnly: false);
        if (member is null) return Results.Forbid();
        var row = await db.RawMaterials.AsNoTracking().SingleOrDefaultAsync(x => x.BusinessId == member.BusinessId && x.Id == id, ct);
        return row is null ? Results.NotFound() : Results.Ok(StockView(row));
    }

    private static async Task<IResult> CreateStockAsync(NewMaterial input, ClaimsPrincipal principal, ICurrentBusiness current,
        MarketplaceDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var member = await WorkOrderEndpoints.MemberAsync(principal, current, db, ct, productionOnly: false);
        if (member?.Role != BusinessMemberRole.Owner) return Results.Forbid();
        var sku = input.Sku?.Trim().ToUpperInvariant();
        var name = input.Name?.Trim();
        if (string.IsNullOrWhiteSpace(sku) || sku.Length > 64 || string.IsNullOrWhiteSpace(name) || name.Length > 160
            || input.Unit is not { } unit || !Enum.IsDefined(unit))
            throw Rule("invalid_material", "Enter a SKU, name and supported material unit.");

        if (await db.RawMaterials.AnyAsync(x => x.BusinessId == member.BusinessId && x.Sku == sku, ct))
            throw DuplicateSku();

        var now = clock.GetUtcNow().UtcDateTime;
        var row = new RawMaterial { BusinessId = member.BusinessId, Sku = sku, Name = name, Unit = unit,
            CreatedAtUtc = now, UpdatedAtUtc = now };
        db.RawMaterials.Add(row);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is MySqlException { Number: 1062 })
        {
            throw DuplicateSku();
        }
        return Results.Created($"/api/v1/inventory/stock/{row.Id}", StockView(row));
    }

    private static async Task<IResult> ListMovementsAsync(long? materialId, MaterialMovementKind? kind, int? page, int? pageSize,
        ClaimsPrincipal principal, ICurrentBusiness current, MarketplaceDbContext db, CancellationToken ct)
    {
        var member = await WorkOrderEndpoints.MemberAsync(principal, current, db, ct, productionOnly: false);
        if (member is null) return Results.Forbid();
        if (materialId is <= 0 || kind.HasValue && !Enum.IsDefined(kind.Value) || !ValidPage(page, pageSize)) return Results.BadRequest();
        var query = db.MaterialMovements.AsNoTracking().Where(x => x.BusinessId == member.BusinessId);
        if (materialId.HasValue) query = query.Where(x => x.RawMaterialId == materialId);
        if (kind.HasValue) query = query.Where(x => x.Kind == kind);
        return await PageAsync(query, page, pageSize, ct);
    }

    private static async Task<IResult> ListConsumptionAsync(long id, int? page, int? pageSize, ClaimsPrincipal principal,
        ICurrentBusiness current, MarketplaceDbContext db, CancellationToken ct)
    {
        var member = await WorkOrderEndpoints.MemberAsync(principal, current, db, ct);
        if (member is null) return Results.Forbid();
        if (!ValidPage(page, pageSize)) return Results.BadRequest();
        if (!await db.WorkOrders.AnyAsync(x => x.Id == id && x.BusinessId == member.BusinessId, ct))
            return Results.NotFound();
        return await PageAsync(db.MaterialMovements.AsNoTracking().Where(x => x.BusinessId == member.BusinessId && x.WorkOrderId == id),
            page, pageSize, ct);
    }

    private static async Task<IResult> RecordAsync(MaterialMovementKind kind, MovementInput input, long? workOrderId,
        int? expectedWorkOrderVersion, ClaimsPrincipal principal, ICurrentBusiness current, MarketplaceDbContext db,
        TimeProvider clock, CancellationToken ct)
    {
        var member = await WorkOrderEndpoints.MemberAsync(principal, current, db, ct, productionOnly: workOrderId.HasValue);
        if (member is null || !workOrderId.HasValue && member.Role != BusinessMemberRole.Owner) return Results.Forbid();

        WorkOrder? order = null;
        if (workOrderId.HasValue)
        {
            order = await db.WorkOrders.SingleOrDefaultAsync(x => x.BusinessId == member.BusinessId && x.Id == workOrderId, ct);
            if (order is null) return Results.NotFound();
            if (member.Role != BusinessMemberRole.Owner && order.AssignedUserId != member.UserId) return Results.Forbid();
        }

        var note = input.Note?.Trim();
        if (string.IsNullOrEmpty(note)) note = null;
        if (input.RequestKey == Guid.Empty || input.MaterialId <= 0 || input.Quantity is not { } quantity
            || quantity is < 0 or > MaximumBalance || decimal.Round(quantity, 3) != quantity
            || kind != MaterialMovementKind.Adjustment && quantity == 0 || note?.Length > 1000
            || input.ExpectedMaterialVersion is null or < 0 || order is not null && (expectedWorkOrderVersion is null or < 0))
            throw Rule("invalid_material_movement", "Enter a valid material, quantity, request key and current version.");
        if (kind == MaterialMovementKind.Adjustment && note is null)
            throw Rule("material_adjustment_reason_required", "Add a reason for the adjustment.");

        var previous = await FindMovementAsync(member.BusinessId, input.RequestKey, db, ct);
        if (previous is not null) return Replay(previous, kind, input.MaterialId, workOrderId, quantity, note);

        var material = await db.RawMaterials.SingleOrDefaultAsync(x => x.BusinessId == member.BusinessId && x.Id == input.MaterialId, ct);
        if (material is null) return Results.NotFound();
        if (material.Unit is ProductUnit.Piece or ProductUnit.Set && decimal.Truncate(quantity) != quantity)
            throw Rule("material_quantity_must_be_whole", "Enter a whole quantity for pieces or sets.");
        if (material.Version != input.ExpectedMaterialVersion || order is not null && order.Version != expectedWorkOrderVersion)
            throw Rule("material_movement_version_conflict", "Refresh the stock and work order before retrying.", 409);
        if (order is not null && order.Stage != WorkOrderStage.InProduction)
            throw Rule("work_order_not_in_production", "Material consumption is available during production.", 409);

        var delta = kind switch
        {
            MaterialMovementKind.Receipt => quantity,
            MaterialMovementKind.Adjustment => quantity - material.OnHand,
            _ => -quantity
        };
        var balance = material.OnHand + delta;
        if (balance < 0) throw Rule("insufficient_material_stock", "There is not enough raw material stock.", 409);
        if (balance > MaximumBalance || delta == 0)
            throw Rule("invalid_material_balance", "The movement must change the balance within the allowed range.");

        var now = clock.GetUtcNow().UtcDateTime;
        material.OnHand = balance;
        material.Version++;
        material.UpdatedAtUtc = now;
        if (order is not null)
        {
            order.Version++;
            order.UpdatedAtUtc = now;
        }
        var movement = new MaterialMovement
        {
            BusinessId = member.BusinessId, RawMaterialId = material.Id, WorkOrderId = order?.Id, RequestKey = input.RequestKey,
            Kind = kind, InputQuantity = quantity, Delta = delta, BalanceAfter = balance, MaterialVersionAfter = material.Version,
            WorkOrderVersionAfter = order?.Version, ActorUserId = member.UserId, Note = note, CreatedAtUtc = now, UpdatedAtUtc = now
        };
        db.MaterialMovements.Add(movement);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || ex.InnerException is MySqlException { Number: 1062 })
        {
            // A simultaneous request may have already committed exactly this movement.
            previous = await FindMovementAsync(member.BusinessId, input.RequestKey, db, ct);
            if (previous is not null) return Replay(previous, kind, input.MaterialId, workOrderId, quantity, note);
            if (ex is not DbUpdateConcurrencyException) throw;
            throw Rule("material_movement_version_conflict", "Refresh the stock and work order before retrying.", 409);
        }
        return Results.Ok(MovementView(movement));
    }

    private static IResult Replay(MaterialMovement prior, MaterialMovementKind kind, long materialId,
        long? workOrderId, decimal quantity, string? note)
    {
        if (prior.Kind != kind || prior.RawMaterialId != materialId || prior.WorkOrderId != workOrderId
            || prior.InputQuantity != quantity || prior.Note != note)
            throw Rule("material_movement_key_conflict", "This request key was used with different details.", 409);
        return Results.Ok(MovementView(prior));
    }

    private static Task<MaterialMovement?> FindMovementAsync(long businessId, Guid key, MarketplaceDbContext db, CancellationToken ct) =>
        db.MaterialMovements.AsNoTracking().SingleOrDefaultAsync(x => x.BusinessId == businessId && x.RequestKey == key, ct);

    private static async Task<IResult> PageAsync(IQueryable<MaterialMovement> query, int? page, int? pageSize, CancellationToken ct)
    {
        var number = page ?? 1;
        var size = pageSize ?? 20;
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(x => x.Id).Skip((number - 1) * size).Take(size).ToListAsync(ct);
        return Results.Ok(new PagedResponse<Movement>(rows.Select(MovementView).ToList(), total, number, size));
    }

    private static bool ValidPage(int? page, int? size) =>
        (page ?? 1) is >= 1 and <= 1_000_000 && (size ?? 20) is >= 1 and <= 100;

    private static Stock StockView(RawMaterial row) => new(row.Id, row.Sku, row.Name, row.Unit, row.OnHand, row.Version, row.UpdatedAtUtc);
    private static Movement MovementView(MaterialMovement row) => new(row.Id, row.RawMaterialId, row.WorkOrderId, row.Kind,
        row.InputQuantity, row.Delta, row.BalanceAfter, row.MaterialVersionAfter, row.WorkOrderVersionAfter, row.ActorUserId, row.Note, row.CreatedAtUtc);
    private static RuleViolationException Rule(string code, string message, int status = 400) => new(code, message, status);
    private static RuleViolationException DuplicateSku() => Rule("duplicate_material_sku", "This business already uses that SKU.", 409);
}
