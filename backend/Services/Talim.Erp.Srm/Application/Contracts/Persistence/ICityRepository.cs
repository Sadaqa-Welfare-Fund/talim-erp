using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Application.Contracts.Persistence;

/// <summary>
/// Bespoke City repository (AGENTS.md rule #4). The slice's reads express themselves as specifications; the
/// two members here exist for the CONSUMERS of the catalogue, not for its own CRUD. Validating that the
/// parent country exists is a Countries rule and lives on <c>ICountryRepository</c>, not here.
/// </summary>
public interface ICityRepository : IRepository<City>, IReadRepository<City>
{
    /// <summary>Whether a city with this id exists AND belongs to this country — one query proving both, the
    /// application-layer coherence check every consumer referencing a city beside a country runs before
    /// persisting. Does **not** filter by <c>IsActive</c>, deliberately: reference checks in this family
    /// prove existence and parentage, never activeness — retirement removes a city from the picker, it does
    /// not invalidate a submission already carrying it (the `catalogues` spec requires retired references to
    /// keep resolving).</summary>
    Task<bool> ExistsInCountryAsync(Guid cityId, Guid countryId, CancellationToken cancellationToken);

    /// <summary>The city rows for the supplied ids, in one lookup. Takes a set rather than a single id because
    /// a page of contacts, partners or projects resolves every referenced city name from one query. Does
    /// **not** filter by <c>IsActive</c> and does not filter by country: a row referencing a city that has
    /// since been retired must still read back with that city's name. The counterpart on
    /// <c>ICountryRepository.ListByIdsAsync</c> states the same rule for the same reason.</summary>
    Task<IReadOnlyList<City>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken);
}
