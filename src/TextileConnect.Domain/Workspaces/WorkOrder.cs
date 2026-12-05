namespace TextileConnect.Domain.Workspaces;

public sealed class WorkOrder
{
    public long Id { get; set; }
    public long BusinessId { get; set; }
    public required string Title { get; set; }
    public string? Note { get; set; }
    public int TargetQuantity { get; set; }
    public string? AssignedUserId { get; set; }
    public WorkOrderStage Stage { get; set; }
    public int Version { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public enum WorkOrderStage { Planned = 0, InProduction = 1, QualityCheck = 2, Completed = 3, Cancelled = 4 }
