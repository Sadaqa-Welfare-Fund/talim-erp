using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Enums;

namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>Shared valid Partner construction — the required core (type, email). The phone and the address are
/// supplied here for the cases that want a complete profile, and are optional: a partner can be built from the
/// core alone. Apply the aggregate's focused setters to vary the rest.</summary>
internal static class PartnerTestData
{
    public static readonly Guid DefaultCountryId = Guid.NewGuid();
    public static readonly Guid DefaultCityId = Guid.NewGuid();
    public static readonly Guid DefaultPartnerTypeId = Guid.NewGuid();
    public static readonly DateTimeOffset DefaultNow = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    public static Partner ValidPartner(
        string name = "Acme Relief", DateTimeOffset? nowUtc = null, PartnerStatus? status = null) =>
        Partner.Create(
            name,
            nowUtc ?? DefaultNow,
            DefaultPartnerTypeId,
            ValidEmail(),
            ValidPhone(),
            ValidAddress(),
            status);

    public static EmailAddress ValidEmail() => EmailAddress.Create("hi@acme.org");

    public static PhoneNumber ValidPhone() => PhoneNumber.Create("+61400000000");

    public static Address ValidAddress() =>
        Address.Create("1 George St", null, DefaultCityId, "NSW", "2000", DefaultCountryId);
}
