using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates;

namespace Talim.Erp.Srm.Application.Contracts.Persistence;

/// <summary>Bespoke PartnerAssessmentRating repository (AGENTS.md rule #4).</summary>
public interface IPartnerAssessmentRatingRepository
    : IRepository<PartnerAssessmentRating>, IReadRepository<PartnerAssessmentRating>
{
    /// <summary>
    /// Loads a rating by its id, or <c>null</c> when there is no such rating — including when it has been
    /// retracted, a retracted rating being one that no longer exists as far as any read is concerned.
    /// <para>
    /// Deliberately not the inherited <c>GetByIdAsync</c>, and deliberately not named like it: that one
    /// resolves to EF's <c>FindAsync</c>, a primary-key lookup that consults the change tracker before it
    /// queries, so whether a retracted rating comes back from it is a property of the persistence framework
    /// rather than a decision this module made. This goes through
    /// <c>PartnerAssessmentRatingByIdSpecification</c> — a plain LINQ query, so the global soft-delete filter
    /// applies. The name says which of the two you are getting, the same way
    /// <c>INoteRepository.GetVisibleByIdAsync</c> does.
    /// </para>
    /// </summary>
    Task<PartnerAssessmentRating?> GetVisibleByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// One partner's live ratings collapsed to a mean and a count per criterion, grouped server-side.
    /// <para>
    /// Returns an entry only for a criterion that has at least one live rating — a criterion nobody has rated
    /// produces no group. That is deliberate: an unrated criterion contributes nothing to the score, so the
    /// query has nothing to say about it, and pairing it with the criteria that can still be rated is a
    /// decision the handler makes with the catalogue in hand.
    /// </para>
    /// <para>
    /// One method rather than one per number, as every other aggregate read in this module is — how many
    /// queries stand behind it is an implementation detail. Takes no filter beyond the partner: the score
    /// describes a partner whole.
    /// </para>
    /// </summary>
    Task<IReadOnlyList<CriterionRatingAggregate>> GetCriterionAveragesAsync(
        Guid partnerId, CancellationToken cancellationToken);
}
