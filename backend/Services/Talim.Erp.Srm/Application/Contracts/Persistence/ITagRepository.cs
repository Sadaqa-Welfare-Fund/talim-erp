using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;

namespace Talim.Erp.Srm.Application.Contracts.Persistence;

public interface ITagRepository : IRepository<Tag>, IReadRepository<Tag>
{
    /// <summary>True when the supplied id exists in the Tags catalogue.</summary>
    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The tag rows for the supplied ids, in one lookup. A record carries many tags, so this is the
    /// shape both the write path (verify every referenced id exists) and the read path (name a page's tags)
    /// need. Does **not** filter by <c>IsActive</c>: a record already carrying a retired tag must still read
    /// back with that tag's name.</summary>
    Task<IReadOnlyList<Tag>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken);
}
