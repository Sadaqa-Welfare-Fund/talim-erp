using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Domain.Catalogues.ProjectTypes.Aggregates;

namespace Talim.Erp.Srm.Application.Contracts.Persistence;

public interface IProjectTypeRepository : IRepository<ProjectType>, IReadRepository<ProjectType>
{
    /// <summary>True when the supplied id exists in the ProjectTypes catalogue. A campaign references exactly
    /// one type, so this is the single-id counterpart of the other catalogues' <c>AllExistAsync</c>.</summary>
    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The project-type rows for the supplied ids, in one lookup. Takes a set rather than a single id
    /// because a list resolves a whole page from one query — a project has one type, a page has many
    /// campaigns. Does **not** filter by <c>IsActive</c>: a project referencing a retired type must still read
    /// back with that type's name.</summary>
    Task<IReadOnlyList<ProjectType>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken);
}
