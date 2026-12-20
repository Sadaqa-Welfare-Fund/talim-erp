using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Partners.Aggregates;

namespace Talim.Erp.Srm.Domain.Partners.Specifications;

/// <summary>
/// Finds a partner by name, case-insensitively and ignoring surrounding whitespace — the lookup behind the
/// unique-name rule.
/// <para>
/// This is the message-producing half of the rule, not the rule itself. The guarantee is the unique index on
/// the computed <c>NormalizedName</c> column, which holds even when two writers each check before the other
/// writes; what this adds is a sentence on the field instead of a constraint violation. Mirrors
/// <c>PartnerTypeByNameSpecification</c>.
/// </para>
/// <para>
/// <c>ToLower()</c> on the column, not <c>ToLowerInvariant()</c>: that is what Npgsql translates to
/// <c>lower("Name")</c>, the exact expression the index is built on, so the lookup can use it. The parameter is
/// lowered invariantly because it is our own comparison key rather than a database value.
/// </para>
/// </summary>
public sealed class PartnerByNameSpecification : Specification<Partner>
{
    public PartnerByNameSpecification(string name)
    {
        var normalized = (name ?? string.Empty).Trim().ToLowerInvariant();
        Query.Where(p => p.Name.ToLower() == normalized);
    }
}
