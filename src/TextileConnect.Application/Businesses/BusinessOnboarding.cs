using TextileConnect.Domain.Businesses;

namespace TextileConnect.Application.Businesses;

public sealed record BusinessKindOption(BusinessKind BusinessKind, string Name, BusinessType BusinessType);

public static class BusinessOnboarding
{
    public static IReadOnlyList<BusinessKindOption> Options { get; } = Array.AsReadOnly(new[]
    {
        new BusinessKindOption(BusinessKind.TextileMill, "Textile mill", BusinessType.Manufacturer),
        new BusinessKindOption(BusinessKind.Manufacturer, "Manufacturer", BusinessType.Manufacturer),
        new BusinessKindOption(BusinessKind.WholesaleSeller, "Wholesale seller", BusinessType.Manufacturer),
        new BusinessKindOption(BusinessKind.Designer, "Designer", BusinessType.Retailer),
        new BusinessKindOption(BusinessKind.Boutique, "Boutique", BusinessType.Retailer),
        new BusinessKindOption(BusinessKind.Tailor, "Tailor", BusinessType.Retailer),
        new BusinessKindOption(BusinessKind.GarmentFactory, "Garment factory", BusinessType.Retailer)
    });

    public static BusinessKindOption? Find(BusinessKind kind) => Options.FirstOrDefault(x => x.BusinessKind == kind);
}
