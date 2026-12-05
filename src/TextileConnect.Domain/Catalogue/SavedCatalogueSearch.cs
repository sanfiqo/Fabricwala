namespace TextileConnect.Domain.Catalogue;

public sealed class SavedCatalogueSearch
{
    public long Id { get; set; }
    public long BusinessId { get; set; }
    public required string UserId { get; set; }
    public required string Name { get; set; }
    public required string FiltersJson { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
