using Ardalis.Result;
using Mediator;
using Microsoft.Extensions.Logging;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;

namespace Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Commands.RetractPartnerAssessmentRating;

/// <summary>
/// Withdraws a rating its author regrets. Three outcomes and nothing else: the rating is not there (404), it is
/// somebody else's (403), or it goes (204).
/// <para>
/// <strong>403, not 404, for somebody else's rating.</strong> Answering not-found would hide a rating the
/// caller can already read in the partner's list — the same permission covers both — so it buys no secrecy and
/// costs the caller the one message that explains the refusal. <c>RetractNoteCommandHandler</c> records the
/// same reasoning, as does <c>DeletePurchaseOrderNoteCommandHandler</c> in the codebase this grew from.
/// </para>
/// <para>
/// The load goes through <see cref="IPartnerAssessmentRatingRepository.GetVisibleByIdAsync"/> rather than the
/// inherited key lookup, which is what makes retracting an already-retracted rating a deterministic 404 rather
/// than whatever EF's change tracker happens to hold. <c>DeleteAsync</c> then stages a <c>Remove()</c> that
/// <c>SoftDeleteInterceptor</c> turns into an update: the row survives, invisible, and stops counting toward
/// anything computed from ratings.
/// </para>
/// <para>
/// One lookup exists purely for the record this leaves: the rating holds the criterion's id, and the activity
/// log wants its name, so the criterion is resolved here rather than in the log handler. A retraction is a rare,
/// single-record, user-initiated act — one round trip is not a path worth optimising, and resolving it here
/// keeps the log handler a pure writer, as every other handler on that log is.
/// </para>
/// </summary>
public sealed class RetractPartnerAssessmentRatingCommandHandler(
    IPartnerAssessmentRatingRepository repository,
    IAssessmentCriterionRepository criteria,
    ICurrentUserContext currentUser,
    TimeProvider timeProvider,
    ILogger<RetractPartnerAssessmentRatingCommandHandler> logger)
    : IRequestHandler<RetractPartnerAssessmentRatingCommand, Result>
{
    private readonly ILogger<RetractPartnerAssessmentRatingCommandHandler> _logger = logger;

    public async ValueTask<Result> Handle(RetractPartnerAssessmentRatingCommand request, CancellationToken ct)
    {
        var rating = await repository.GetVisibleByIdAsync(request.Id, ct);
        if (rating is null)
        {
            return Result.NotFound();
        }

        // An unresolved actor is nobody, and nobody is not the author. Comparing a null against the author id
        // rather than throwing keeps the answer a 403 — the caller is being refused, not erroring.
        if (currentUser.LocalUserId != rating.RatedByUserId)
        {
            return Result.Forbidden();
        }

        // Asked for explicitly, and it has to be: DeleteAsync stages a Remove() that SoftDeleteInterceptor
        // rewrites into an update, so no domain code on the aggregate runs and nothing else would raise the
        // event. Without this line the partner's stored score stays right after every recording and wrong after
        // every correction, silently.
        rating.Retract(timeProvider.GetUtcNow(), await ResolveCriterionNameAsync(rating.AssessmentCriterionId, ct));

        await repository.DeleteAsync(rating, ct);
        return Result.Success();
    }

    /// <summary>
    /// The criterion's name for the log description, or <c>null</c> if it cannot be found.
    /// <para>
    /// The absence is unreachable through any write path — the criterion catalogue offers no delete, so a live
    /// rating's criterion is always there — which is exactly why it is logged rather than ignored: reaching it
    /// means the data is wrong, not that the caller did something unusual. It does not refuse the retraction,
    /// because failing a user's correction over a missing audit adjective would trade a cosmetic gap for a real
    /// outage. <c>ActivityActorNameResolver</c> takes the same position on a stamp it cannot resolve.
    /// </para>
    /// </summary>
    private async Task<string?> ResolveCriterionNameAsync(Guid criterionId, CancellationToken ct)
    {
        var criterion = (await criteria.ListByIdsAsync([criterionId], ct)).FirstOrDefault();
        if (criterion is not null)
        {
            return criterion.Name;
        }

        _logger.LogWarning(
            "Assessment criterion {CriterionId} was not found while retracting a rating that references it; the "
            + "activity-log row will name no criterion. The criterion catalogue offers no delete, so this row "
            + "did not come from the usual write path.",
            criterionId);

        return null;
    }
}
