using TextileConnect.Domain.Catalogue;

namespace TextileConnect.Domain.Businesses;

/// <summary>A certificate the mill says it holds. Until an admin check record exists (P15.2) it is shown as "Self-declared", never "Verified".</summary>
[Flags]
public enum MillCertificate { None = 0, OekoTex = 1, Iso = 2, Gots = 4 }

/// <summary>
/// The public profile of a manufacturer (spec docs/ui-v3/27): one row per business, written by the mill. Capacity is a quantity per month in CapacityUnit,
/// not money. Response rate, reply time, repeat buyers and the minimum order are computed from orders and products, never typed in.
/// </summary>
public sealed class MillProfile : ITimestamped
{
    public long BusinessId { get; set; }
    public string? About { get; set; }
    public int? YearEstablished { get; set; }
    public decimal? MonthlyCapacity { get; set; }
    public ProductUnit? CapacityUnit { get; set; }
    public int? LeadTimeDays { get; set; }
    public int? MachineCount { get; set; }
    public MillCertificate Certificates { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
