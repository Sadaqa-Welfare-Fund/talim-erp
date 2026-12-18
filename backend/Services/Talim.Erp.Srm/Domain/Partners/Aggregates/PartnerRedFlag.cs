namespace Talim.Erp.Srm.Domain.Partners.Aggregates;

/// <summary>
/// A partner ↔ red-flag reference — a link child entity of the Partner aggregate carrying only the
/// foreign-key id (reference-by-id; Partner never navigates into the RedFlag aggregate). Persisted in its
/// own join table with an FK to the RedFlags table, giving referential integrity the previous jsonb array of
/// names could not.
/// </summary>
public sealed class PartnerRedFlag
{
    private PartnerRedFlag()
    {
    }

    public PartnerRedFlag(Guid redFlagId) => RedFlagId = redFlagId;

    public Guid RedFlagId { get; private set; }
}
