using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Aggregates;

namespace Talim.Erp.Srm.Application.Contracts.Persistence;

public interface IProgramAreaRepository : IRepository<ProgramArea>, IReadRepository<ProgramArea>
{
    /// <summary>True when every supplied id exists in the ProgramAreas catalogue, resolved in one lookup.
    /// Duplicate ids are collapsed and an empty set is vacuously true: this check only answers "supplied but
    /// unknown" — "required" is the caller's stateless validation.</summary>
    Task<bool> AllExistAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken);

    /// <summary>The program-area rows for the supplied ids, in one lookup — the read side's counterpart to
    /// <see cref="AllExistAsync"/>, which runs the same query and keeps only the count. Does **not** filter by
    /// <c>IsActive</c>: a partner referencing a retired row must still read back with that row's name.</summary>
    Task<IReadOnlyList<ProgramArea>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken);
}
