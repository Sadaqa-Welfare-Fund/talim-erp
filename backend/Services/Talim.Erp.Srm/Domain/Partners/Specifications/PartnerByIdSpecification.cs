using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Partners.Aggregates;

namespace Talim.Erp.Srm.Domain.Partners.Specifications;

/// <summary>
/// Loads one partner whole: the root plus its catalogue and tag link rows.
/// <para>
/// The links are not optional detail — <c>PartnerMappers.ToDto</c> projects every one of them, and the
/// full-replace setters clear against what is loaded. A partner fetched without them reads as referencing
/// nothing and writes as if it referenced nothing, which is indistinguishable from a partner that truly has no
/// references. That is why this spec exists rather than a plain id lookup: <c>GetByIdAsync</c> resolves to
/// <c>FindAsync</c>, a primary-key lookup that never loads a navigation.
/// </para>
/// <para>
/// The <c>Include</c> here is Ardalis.Specification's, not EF's, so the Domain layer names no persistence type
/// (enforced by the <c>Domain_layer_has_no_infrastructure_dependencies</c> arch test).
/// </para>
/// </summary>
public sealed class PartnerByIdSpecification : Specification<Partner>, ISingleResultSpecification<Partner>
{
    public PartnerByIdSpecification(Guid id) =>
        Query.Where(p => p.Id == id)
            .Include(p => p.Countries)
            .Include(p => p.ProgramAreas)
            .Include(p => p.RedFlags)
            .Include(p => p.Tags)
            // Four collections in one statement would multiply into a cartesian row set (countries × areas ×
            // flags × tags per partner); split, each collection is its own query and the row count stays additive.
            .AsSplitQuery();
}
