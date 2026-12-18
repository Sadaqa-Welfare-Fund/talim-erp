using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Contacts.Aggregates;

namespace Talim.Erp.Srm.Domain.Contacts.Specifications;

/// <summary>
/// Matches the contacts whose ids are in the given set — one lookup so a read referencing a contact can name it
/// without a query per row.
/// <para>
/// Criteria-only, unlike <see cref="ContactByIdSpecification"/>: this serves an { id, name } projection, so the
/// language links it deliberately leaves out would be loaded and discarded.
/// </para>
/// </summary>
public sealed class ContactsByIdsSpecification : Specification<Contact>
{
    public ContactsByIdsSpecification(IEnumerable<Guid> ids)
    {
        var set = ids.Distinct().ToHashSet();
        Query.Where(c => set.Contains(c.Id));
    }
}
