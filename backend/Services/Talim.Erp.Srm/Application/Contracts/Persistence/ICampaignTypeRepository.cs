using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;

namespace Talim.Erp.Srm.Application.Contracts.Persistence;

public interface ICampaignTypeRepository : IRepository<CampaignType>, IReadRepository<CampaignType>
{
    /// <summary>True when the supplied id exists in the CampaignTypes catalogue. A campaign references exactly
    /// one type, so this is the single-id counterpart of the other catalogues' <c>AllExistAsync</c>.</summary>
    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The campaign-type rows for the supplied ids, in one lookup. Takes a set rather than a single id
    /// because a list resolves a whole page from one query — a campaign has one type, a page has many
    /// campaigns. Does **not** filter by <c>IsActive</c>: a campaign referencing a retired type must still read
    /// back with that type's name.</summary>
    Task<IReadOnlyList<CampaignType>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken);
}
