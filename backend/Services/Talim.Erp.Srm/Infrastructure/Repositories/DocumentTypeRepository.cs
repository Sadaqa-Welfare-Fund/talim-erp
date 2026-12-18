using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Repositories;

/// <summary>Bespoke DocumentType repository (AGENTS.md rule #4).</summary>
public sealed class DocumentTypeRepository(SrmDbContext dbContext)
    : EfRepository<SrmDbContext, DocumentType>(dbContext), IDocumentTypeRepository
{
    public async Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        id != Guid.Empty
        && await CountAsync(new DocumentTypesByIdsSpecification([id]), cancellationToken) == 1;

    public async Task<IReadOnlyList<DocumentType>> ListByIdsAsync(
        IEnumerable<Guid> ids,
        CancellationToken cancellationToken)
    {
        var distinct = ids.Distinct().ToList();
        return distinct.Count == 0
            ? []
            : await ListAsync(new DocumentTypesByIdsSpecification(distinct), cancellationToken);
    }
}
