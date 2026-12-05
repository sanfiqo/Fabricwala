using FluentValidation;
using FluentValidation.Results;
using TextileConnect.Domain.Businesses;

namespace TextileConnect.Application.Businesses;

public sealed record BusinessCreateRequest(BusinessType? BusinessType, string LegalName, string DisplayName,
    string? Phone = null, string? Email = null, string? Gstin = null, string? Pincode = null, string? OwnerName = null,
    BusinessKind? BusinessKind = null)
{
    public Business ToBusiness(string? accountPhone)
    {
        var type = BusinessType ?? Domain.Businesses.BusinessType.Retailer;
        if (BusinessKind is { } kind)
        {
            var option = BusinessOnboarding.Find(kind);
            if (option is null)
                throw new ValidationException(new[] { new ValidationFailure("businessKind", "Choose a supported business kind.") });
            if (BusinessType is { } supplied && supplied != option.BusinessType)
                throw new ValidationException(new[] { new ValidationFailure("businessType", "Business type does not match the selected business kind.") });
            type = option.BusinessType;
        }

        return new Business
        {
            BusinessType = type, BusinessKind = BusinessKind, LegalName = LegalName, DisplayName = DisplayName,
            Phone = Phone ?? accountPhone ?? string.Empty, Email = Email, Gstin = Gstin, OwnerName = OwnerName
        };
    }
}
