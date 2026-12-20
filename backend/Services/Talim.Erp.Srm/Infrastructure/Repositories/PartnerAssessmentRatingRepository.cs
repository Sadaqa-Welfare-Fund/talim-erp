using Microsoft.EntityFrameworkCore;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Specifications;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Repositories;

/// <summary>Bespoke PartnerAssessmentRating repository (AGENTS.md rule #4). <c>DeleteAsync</c> is inherited and
/// needs no override: it stages a <c>Remove()</c>, <c>TransactionBehavior</c> commits, and
/// <c>SoftDeleteInterceptor</c> turns the delete into an update — the row is never removed.</summary>
public sealed class PartnerAssessmentRatingRepository : EfRepository<SrmDbContext, PartnerAssessmentRating>,
    IPartnerAssessmentRatingRepository
{
    private readonly SrmDbContext _dbContext;

    /// <summary>Written out rather than as a primary constructor: the context is both handed to the base
    /// repository and held here for the grouped aggregate, and capturing a primary-constructor parameter that
    /// is also passed to the base is CS9107 — an error under warnings-as-errors.</summary>
    public PartnerAssessmentRatingRepository(SrmDbContext dbContext) : base(dbContext) => _dbContext = dbContext;

    public Task<PartnerAssessmentRating?> GetVisibleByIdAsync(Guid id, CancellationToken cancellationToken) =>
        FirstOrDefaultAsync(new PartnerAssessmentRatingByIdSpecification(id), cancellationToken);

    public async Task<IReadOnlyList<CriterionRatingAggregate>> GetCriterionAveragesAsync(
        Guid partnerId, CancellationToken cancellationToken)
    {
        // Grouped server-side: one GROUP BY over the (PartnerId, AssessmentCriterionId) index, returning one
        // row per criterion rather than every rating for the handler to fold. The mean is computed in the
        // database over an integer column, so Postgres returns numeric — exact, with the rounding left as a
        // presentation decision the handler makes once.
        //
        // No IgnoreQueryFilters: the global soft-delete filter excluding retracted ratings is the entire reason
        // this feature never mentions retraction. Opting out here would silently put retracted judgements back
        // into every score.
        var aggregates = await _dbContext.PartnerAssessmentRatings
            .Where(r => r.PartnerId == partnerId)
            .GroupBy(r => r.AssessmentCriterionId)
            .Select(g => new CriterionRatingAggregate(
                g.Key,
                (decimal)g.Average(r => r.Score),
                g.Count()))
            .ToListAsync(cancellationToken);

        return aggregates;
    }
}
