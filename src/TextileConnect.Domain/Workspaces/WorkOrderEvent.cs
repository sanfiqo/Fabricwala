namespace TextileConnect.Domain.Workspaces;

public sealed class WorkOrderEvent
{
    public long Id { get; set; }
    public long WorkOrderId { get; set; }
    public WorkOrder? WorkOrder { get; set; }
    public WorkOrderStage Stage { get; set; }
    public required string ActorUserId { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
