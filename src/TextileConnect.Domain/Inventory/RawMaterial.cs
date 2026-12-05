using TextileConnect.Domain.Catalogue;

namespace TextileConnect.Domain.Inventory;

public sealed class RawMaterial
{
    public long Id { get; set; }
    public long BusinessId { get; set; }
    public required string Sku { get; set; }
    public required string Name { get; set; }
    public ProductUnit Unit { get; set; }
    public decimal OnHand { get; set; }
    public int Version { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
