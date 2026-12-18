using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Contacts.Aggregates;

namespace Talim.Erp.Srm.Domain.Contacts.Specifications;

/// <summary>
/// Loads one contact whole: the root plus its language and tag link rows.
/// <para>
/// The <c>Include</c> is not an optimisation — it is what keeps a full-replace write honest. The inherited
/// <c>GetByIdAsync</c> resolves to <c>FindAsync</c>, a primary-key lookup that never loads a navigation: a
/// contact fetched that way presents an empty language set, and <c>SetLanguages</c> then clears against that
/// emptiness, erasing every language the contact had without an error anywhere. It reads as a contact that
/// speaks nothing, which is indistinguishable from a contact that truly references no language — so the
/// system must never produce the first.
/// </para>
/// <para>
/// The tags need it for the same reason, plus one: their write diffs against what is held, so a contact loaded
/// without them would re-insert every kept tag (a duplicate key) and would fail rule A on a retired tag it
/// already carries.
/// </para>
/// <para>
/// The <c>Include</c> here is Ardalis.Specification's, not EF's, so the Domain layer names no persistence type
/// (enforced by the <c>Domain_layer_has_no_infrastructure_dependencies</c> arch test).
/// </para>
/// </summary>
public sealed class ContactByIdSpecification : Specification<Contact>, ISingleResultSpecification<Contact>
{
    public ContactByIdSpecification(Guid id) =>
        Query.Where(c => c.Id == id)
            .Include(c => c.Languages)
            .Include(c => c.Tags)
            // Two collections: one joined query would multiply languages by tags. Split, one query per set.
            .AsSplitQuery();
}
