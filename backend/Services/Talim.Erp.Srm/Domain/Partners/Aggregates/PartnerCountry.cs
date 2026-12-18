namespace Talim.Erp.Srm.Domain.Partners.Aggregates;

/// <summary>
/// A partner ↔ country reference — a link child entity of the Partner aggregate carrying only the
/// foreign-key id (reference-by-id; Partner never navigates into the Country aggregate). Persisted in its
/// own join table with an FK to the Countries table, giving referential integrity.
/// </summary>
public sealed class PartnerCountry
{
    private PartnerCountry()
    {
    }

    public PartnerCountry(Guid countryId) => CountryId = countryId;

    public Guid CountryId { get; private set; }
}
