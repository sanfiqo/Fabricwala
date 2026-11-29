using TextileConnect.Domain.Catalogue;

namespace TextileConnect.Application.Catalogue;

/// <summary>A problem with one row (Row is the line number in the file, the header is row 1) or with a field of it. A row with an error is skipped; the other rows still import.</summary>
public sealed record ProductImportError(int Row, string? Sku, string Field, string Message);

/// <summary>A row that passed every check. ExistingProductId is set when the SKU already belongs to one of the seller's products (the row updates it).</summary>
public sealed record ProductImportRow(int Row, string Sku, string Name, long CategoryId, ProductUnit Unit, int Moq, IReadOnlyList<SellerTierInput> Tiers, decimal GstRate,
    string? HsnCode, string? Material, string? FabricSpec, string? Description, int? Stock, long? ExistingProductId)
{
    public string Action => ExistingProductId is null ? "create" : "update";
}

/// <summary>The review step: Rows (data rows in the file), Ready (rows that would import), NeedFixing (rows with an error), Updates (ready rows whose SKU exists already).</summary>
public sealed record ProductImportPreview(int Rows, int Ready, int NeedFixing, int Updates, IReadOnlyList<ProductImportRow> Items, IReadOnlyList<ProductImportError> Errors);

/// <summary>What happened to one row on publish: Action is created, updated or skipped.</summary>
public sealed record ProductImportOutcome(int Row, string Sku, long? ProductId, string Action);

public sealed record ProductImportResult(string FileName, int Rows, int Added, int Updated, int Skipped, IReadOnlyList<ProductImportOutcome> Products, IReadOnlyList<ProductImportError> Errors);

/// <summary>One import in the seller's import log.</summary>
public sealed record ProductImportLogEntry(DateTime CreatedAt, string FileName, int Rows, int Added, int Updated, int Skipped, string Status);
