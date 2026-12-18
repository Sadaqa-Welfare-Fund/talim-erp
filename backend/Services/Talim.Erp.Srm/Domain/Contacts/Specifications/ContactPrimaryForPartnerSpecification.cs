using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Contacts.Aggregates;

namespace Talim.Erp.Srm.Domain.Contacts.Specifications;

/// <summary>
/// Matches the contact marked primary for a partner — at most one, which the database also guarantees.
/// <para>
/// Criteria-only, deliberately: what reads this needs the contact's own columns to name it, never its language
/// links, and loading them would be work the answer discards.
/// </para>
/// </summary>
public sealed class ContactPrimaryForPartnerSpecification : SingleResultSpecification<Contact>
{
    public ContactPrimaryForPartnerSpecification(Guid partnerId)
    {
        Query.Where(c => c.PrimaryForPartnerId == partnerId).AsNoTracking(false);
    }
}
