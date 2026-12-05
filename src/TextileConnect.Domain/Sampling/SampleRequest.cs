namespace TextileConnect.Domain.Sampling;

public sealed class SampleRequest
{
    public long Id { get; set; }
    public long BuyerBusinessId { get; set; }
    public long SupplierBusinessId { get; set; }
    public long ProductId { get; set; }
    public Guid RequestKey { get; set; }
    public required string ProductTitle { get; set; }
    public string? Note { get; set; }
    public SampleStatus Status { get; set; }
    public int Version { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public enum SampleStatus
{
    Requested = 0, Accepted = 1, Rejected = 2, Dispatched = 3,
    Approved = 4, RevisionRequested = 5, Cancelled = 6
}
