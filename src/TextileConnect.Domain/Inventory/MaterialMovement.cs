namespace TextileConnect.Domain.Inventory;

public sealed class MaterialMovement
{
    public long Id { get; set; }
    public long BusinessId { get; set; }
    public long RawMaterialId { get; set; }
    public long? WorkOrderId { get; set; }
    public Guid RequestKey { get; set; }
    public MaterialMovementKind Kind { get; set; }
    public decimal InputQuantity { get; set; }
    public decimal Delta { get; set; }
    public decimal BalanceAfter { get; set; }
    public int MaterialVersionAfter { get; set; }
    public int? WorkOrderVersionAfter { get; set; }
    public required string ActorUserId { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public enum MaterialMovementKind { Receipt = 1, Adjustment = 2, Consumption = 3 }
