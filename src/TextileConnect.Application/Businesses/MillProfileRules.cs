using FluentValidation;
using FluentValidation.Results;
using TextileConnect.Domain.Businesses;
using TextileConnect.Domain.Catalogue;

namespace TextileConnect.Application.Businesses;

/// <summary>Checks a mill profile edit. Field names are the JSON names. Capacity needs its unit (metre, kg, piece or set; never assumed).</summary>
public static class MillProfileRules
{
    public const int AboutMaxLength = 2000;

    public static MillCertificate Validate(MillProfileRequest request, int currentYear)
    {
        var failures = new List<ValidationFailure>();
        void Fail(string field) => failures.Add(new ValidationFailure(field, "invalid_value"));
        if (request.About?.Trim().Length > AboutMaxLength) Fail("about");
        if (request.YearEstablished is { } year && (year < 1800 || year > currentYear)) Fail("yearEstablished");
        if (request.MonthlyCapacity is { } capacity && (capacity <= 0 || capacity > 1_000_000_000 || decimal.Round(capacity, 2) != capacity)) Fail("monthlyCapacity");
        if ((request.MonthlyCapacity is null) != (request.CapacityUnit is null) || request.CapacityUnit is { } unit && !Enum.IsDefined(unit)) Fail("capacityUnit");
        if (request.LeadTimeDays is < 1 or > 365) Fail("leadTimeDays");
        if (request.MachineCount is < 0 or > 100_000) Fail("machineCount");
        var certificates = MillCertificate.None;
        foreach (var name in request.Certificates ?? [])
        {
            if (Enum.TryParse<MillCertificate>(name, true, out var value) && value != MillCertificate.None && Enum.IsDefined(value) && !int.TryParse(name, out _)) certificates |= value;
            else Fail("certificates");
        }
        if (failures.Count > 0) throw new ValidationException(failures);
        return certificates;
    }

    public static IReadOnlyList<string> Names(MillCertificate certificates) =>
        Enum.GetValues<MillCertificate>().Where(x => x != MillCertificate.None && certificates.HasFlag(x)).Select(x => x.ToString()).ToList();
}
