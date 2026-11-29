using TextileConnect.Domain.Catalogue;

namespace TextileConnect.Application.Businesses;

/// <summary>What a mill types on its profile. Certificates are OekoTex, Iso or Gots (self-declared until an admin checks them).</summary>
public sealed record MillProfileRequest(string? About, int? YearEstablished, decimal? MonthlyCapacity, ProductUnit? CapacityUnit, int? LeadTimeDays, int? MachineCount,
    IReadOnlyList<string>? Certificates);

/// <summary>Figures computed from real orders and products. A rate is null until there are enough orders to say something (see docs/MILL_PROFILE.md).</summary>
public sealed record MillMetrics(int? MinOrderQuantity, ProductUnit? MinOrderUnit, int? ResponseRatePercent, decimal? ReplyTimeHours, int? RepeatBuyerPercent);

public sealed record MillProfileResponse(string? About, int? YearEstablished, int? YearsInBusiness, decimal? MonthlyCapacity, ProductUnit? CapacityUnit, int? LeadTimeDays,
    int? MachineCount, IReadOnlyList<string> Certificates, MillMetrics Metrics);

/// <summary>One row of the verification list. Status is Verified (an admin check is stored; CheckedAt is its date), SelfDeclared or NotProvided.</summary>
public sealed record VerificationItem(string Type, string Status, DateTime? CheckedAt);

/// <summary>One item of the profile strength checklist. Available is false while the feature behind it is not built yet (the item cannot be done).</summary>
public sealed record ProfileStrengthItem(string Key, bool Done, bool Available);

/// <summary>Percent is the share of the 10 items that are done (each item is worth 10).</summary>
public sealed record ProfileStrength(int Percent, IReadOnlyList<ProfileStrengthItem> Items);

/// <summary>The mill's own view: its profile, the public verification list and the strength meter.</summary>
public sealed record SellerProfileResponse(MillProfileResponse Profile, IReadOnlyList<VerificationItem> Verification, ProfileStrength Strength);
