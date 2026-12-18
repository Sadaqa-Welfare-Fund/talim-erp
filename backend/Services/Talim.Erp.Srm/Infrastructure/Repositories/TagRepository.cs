using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Repositories;

/// <summary>Bespoke Tag repository (AGENTS.md rule #4).</summary>
public sealed class TagRepository(SrmDbContext dbContext)
    : EfRepository<SrmDbContext, Tag>(dbContext), ITagRepository
{
    public async Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        await CountAsync(new TagsByIdsSpecification([id]), cancellationToken) == 1;

    public async Task<IReadOnlyList<Tag>> ListByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        var distinct = ids.Distinct().ToList();
        return distinct.Count == 0
            ? []
            : await ListAsync(new TagsByIdsSpecification(distinct), cancellationToken);
    }
}
