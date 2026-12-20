using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>Valid Partner construction. The required core is the type and the email; the phone and the address
/// are supplied for the cases that want a complete profile and are optional. When they are supplied, the
/// address country id and the partner type id must reference seeded catalogue rows. Apply the aggregate's
/// focused setters to vary the rest.</summary>
internal static class PartnerTestData
{
    public static readonly DateTimeOffset DefaultNow = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    public static Partner ValidPartner(
        Guid addressCountryId,
        Guid addressCityId,
        Guid partnerTypeId,
        string name = "Acme Relief",
        DateTimeOffset? nowUtc = null,
        PartnerStatus? status = null) =>
        Partner.Create(
            name,
            nowUtc ?? DefaultNow,
            partnerTypeId,
            EmailAddress.Create("hi@acme.org"),
            PhoneNumber.Create("+61400000000"),
            Address.Create("1 George St", null, addressCityId, "NSW", "2000", addressCountryId),
            status);

    /// <summary>Seeds a city under the given country and returns its id — the address city is a reference now,
    /// and the (country, city) pair must be coherent because the handlers' ExistsInCountryAsync check runs
    /// against the real database here.</summary>
    public static async Task<Guid> SeedCityAsync(SrmDbContext context, Guid countryId, string name = "Sydney")
    {
        var city = City.Create(countryId, name);
        context.Cities.Add(city);
        await context.SaveChangesAsync();
        return city.Id;
    }
}
