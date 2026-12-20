using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Domain.Catalogues.Countries;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;

namespace Talim.Erp.Srm.Application.Contracts.Persistence;

public interface ICountryRepository : IRepository<Country>, IReadRepository<Country>
{
    /// <summary>True when every supplied id exists in the Countries catalogue, resolved in one lookup.
    /// Duplicate ids are collapsed and an empty set is vacuously true: this check only answers "supplied but
    /// unknown" — "required" is the caller's stateless validation.</summary>
    Task<bool> AllExistAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken);

    /// <summary>The country rows for the supplied ids, in one lookup — the read side's counterpart to
    /// <see cref="AllExistAsync"/>, which runs the same query and keeps only the count. Does **not** filter by
    /// <c>IsActive</c>: a partner referencing a retired row must still read back with that row's name.</summary>
    Task<IReadOnlyList<Country>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken);
}
