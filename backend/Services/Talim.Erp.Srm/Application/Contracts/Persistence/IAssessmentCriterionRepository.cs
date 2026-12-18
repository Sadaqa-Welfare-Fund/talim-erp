using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Aggregates;

namespace Talim.Erp.Srm.Application.Contracts.Persistence;

/// <summary>
/// Bespoke AssessmentCriterion repository (AGENTS.md rule #4). The slice's reads all express themselves as
/// specifications, so this adds no members of its own: the list, the by-name-within-type check and the bulk
/// create's existing-name lookup all go through <c>ListAsync</c>/<c>FirstOrDefaultAsync</c> with the
/// specification that carries the partner-type scope. Validating that the parent partner type exists is a
/// PartnerTypes rule and lives on <c>IPartnerTypeRepository</c>, not here.
/// </summary>
public interface IAssessmentCriterionRepository
    : IRepository<AssessmentCriterion>, IReadRepository<AssessmentCriterion>
{
    /// <summary>The criterion rows for the supplied ids, in one lookup. Takes a set rather than a single id
    /// because a partner's score resolves a whole breakdown from one query. Does **not** filter by
    /// <c>IsActive</c>, and does not filter by partner type: a rating recorded against a criterion that has
    /// since been retired — or that belongs to a partner type the partner has since left — must still read back
    /// with that criterion's name, and a by-type list can reach neither. The counterpart on
    /// <c>IPartnerTypeRepository</c> states the same rule for the same reason.</summary>
    Task<IReadOnlyList<AssessmentCriterion>> ListByIdsAsync(
        IEnumerable<Guid> ids, CancellationToken cancellationToken);
}
