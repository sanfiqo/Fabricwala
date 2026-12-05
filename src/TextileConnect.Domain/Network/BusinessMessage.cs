namespace TextileConnect.Domain.Network;

public sealed class BusinessMessage
{
    public long Id { get; set; }
    public long BusinessConnectionId { get; set; }
    public long SenderBusinessId { get; set; }
    public Guid RequestKey { get; set; }
    public required string Body { get; set; }
    public bool Hidden { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
