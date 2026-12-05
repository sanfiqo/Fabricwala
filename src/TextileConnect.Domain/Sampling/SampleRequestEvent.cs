namespace TextileConnect.Domain.Sampling;

public sealed class SampleRequestEvent
{
    public long Id { get; set; }
    public long SampleRequestId { get; set; }
    public SampleRequest? SampleRequest { get; set; }
    public long ActorBusinessId { get; set; }
    public SampleStatus Status { get; set; }
    public string? Note { get; set; }
    public string? TrackingReference { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
