using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Repositories;

/// <summary>Bespoke AssessmentCriterion repository (AGENTS.md rule #4).</summary>
public sealed class AssessmentCriterionRepository(SrmDbContext dbContext)
    : EfRepository<SrmDbContext, AssessmentCriterion>(dbContext), IAssessmentCriterionRepository
{
    public async Task<IReadOnlyList<AssessmentCriterion>> ListByIdsAsync(
        IEnumerable<Guid> ids, CancellationToken cancellationToken)
    {
        var distinct = ids.Distinct().ToList();
        return distinct.Count == 0
            ? []
            : await ListAsync(new AssessmentCriteriaByIdsSpecification(distinct), cancellationToken);
    }
}
