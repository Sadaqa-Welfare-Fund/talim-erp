using Microsoft.EntityFrameworkCore;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Repositories;

/// <summary>Bespoke City repository (AGENTS.md rule #4).</summary>
public sealed class CityRepository(SrmDbContext dbContext)
    : EfRepository<SrmDbContext, City>(dbContext), ICityRepository
{
    private readonly SrmDbContext _dbContext = dbContext;

    public async Task<bool> ExistsInCountryAsync(Guid cityId, Guid countryId, CancellationToken cancellationToken)
        => await _dbContext.Cities
            .AsNoTracking()
            .AnyAsync(c => c.Id == cityId && c.CountryId == countryId, cancellationToken);

    public async Task<IReadOnlyList<City>> ListByIdsAsync(
        IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        var distinct = ids.Distinct().ToList();
        return distinct.Count == 0
            ? []
            : await ListAsync(new CitiesByIdsSpecification(distinct), cancellationToken);
    }
}
