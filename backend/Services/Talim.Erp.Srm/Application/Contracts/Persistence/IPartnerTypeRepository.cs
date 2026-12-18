using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;

namespace Talim.Erp.Srm.Application.Contracts.Persistence;

public interface IPartnerTypeRepository : IRepository<PartnerType>, IReadRepository<PartnerType>
{
    /// <summary>True when the supplied id exists in the PartnerTypes catalogue. A partner references exactly
    /// one type, so this is the single-id counterpart of the other catalogues' <c>AllExistAsync</c>.</summary>
    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The partner-type rows for the supplied ids, in one lookup. Takes a set rather than a single id
    /// because the list resolves a whole page from one query — a partner has one type, a page has many
    /// partners. Does **not** filter by <c>IsActive</c>: a partner referencing a retired type must still read
    /// back with that type's name.</summary>
    Task<IReadOnlyList<PartnerType>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken);
}
