namespace TextileConnect.Domain.Network;

public sealed class BusinessConnection
{
    public long Id { get; set; }
    public long BuyerBusinessId { get; set; }
    public long SupplierBusinessId { get; set; }
    public long RequestedByBusinessId { get; set; }
    public ConnectionStatus Status { get; set; }
    public bool BuyerBlocked { get; set; }
    public bool SupplierBlocked { get; set; }
    public long BuyerReadThroughId { get; set; }
    public long SupplierReadThroughId { get; set; }
    public int Version { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public enum ConnectionStatus { Pending = 0, Accepted = 1, Declined = 2, Cancelled = 3 }
