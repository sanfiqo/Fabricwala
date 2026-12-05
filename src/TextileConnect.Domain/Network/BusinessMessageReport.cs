namespace TextileConnect.Domain.Network;

public sealed class BusinessMessageReport
{
    public long Id { get; set; }
    public long BusinessMessageId { get; set; }
    public long ReporterBusinessId { get; set; }
    public required string Reason { get; set; }
    public MessageReportStatus Status { get; set; }
    public string? ReviewNote { get; set; }
    public string? ReviewedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public enum MessageReportStatus { Open = 0, Dismissed = 1, MessageHidden = 2 }
