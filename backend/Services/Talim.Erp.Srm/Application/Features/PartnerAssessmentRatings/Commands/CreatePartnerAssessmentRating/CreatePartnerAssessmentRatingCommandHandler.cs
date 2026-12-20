using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Aggregates;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates;

namespace Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Commands.CreatePartnerAssessmentRating;

/// <summary>
/// Verifies every reference the submission names, then records the whole batch. Each check is a question owned
/// by another aggregate and asked through that aggregate's bespoke repository; the author goes through the
/// cross-module <see cref="IUserDirectory"/> seam, because it names a user in Identity rather than a row this
/// module can reach. The validator has already ruled on shape — everything here needs a query, which is what
/// keeps it out of the validator.
/// <para>
/// <strong>Every lookup is hoisted out of the entry loop.</strong> There is one author per request, one partner
/// per request, and one query for every criterion named however many entries name them. The loop that remains
/// asks nothing of the database: it reads a dictionary. Calling the single-rating checks per entry instead
/// would turn a twenty-entry submission into sixty round trips to answer three questions, two of which have
/// the same answer every time.
/// </para>
/// <para>
/// The partner load is the inherited key lookup, which reads the root row and no navigation. That is the whole
/// requirement: this handler wants one column off the partner — its type — and must not drag the partner's
/// references, or its ratings, into memory to get it.
/// </para>
/// <para>
/// <strong>All-or-nothing, and nothing is staged until everything is known good.</strong> A failure
/// <c>Result</c> returned after staging is discarded by <c>TransactionBehavior</c>, which clears the change
/// tracker rather than committing — but relying on that would make the guarantee a safety net's job. Refusals
/// are collected in full before any entry is created, so several bad entries come back in one response instead
/// of one per round trip.
/// </para>
/// </summary>
public sealed class CreatePartnerAssessmentRatingCommandHandler(
    IPartnerAssessmentRatingRepository repository,
    IPartnerRepository partners,
    IAssessmentCriterionRepository criteria,
    IUserDirectory users,
    IPartnerAssessmentRatingReferenceNameResolver names,
    TimeProvider timeProvider)
    : IRequestHandler<CreatePartnerAssessmentRatingCommand, Result<IReadOnlyList<PartnerAssessmentRatingDto>>>
{
    public async ValueTask<Result<IReadOnlyList<PartnerAssessmentRatingDto>>> Handle(
        CreatePartnerAssessmentRatingCommand request, CancellationToken ct)
    {
        // Resolving an identity is not the same as being allowed to act: a caller whose local mirror exists but
        // has since been deactivated can still be holding a token that has not expired. One author per
        // submission, so this is asked once regardless of how many entries it carries.
        if (!await users.IsActiveUserAsync(request.RatedByUserId!.Value, ct))
        {
            return Invalid(new ValidationError
            {
                Identifier = nameof(request.RatedByUserId),
                ErrorMessage = "The rating author does not name an active user.",
            });
        }

        // NotFound rather than Invalid: the partner is the resource being addressed — it is in the route — not
        // an input the caller retypes. A missing partner refuses the whole submission, whatever it contained.
        var partner = await partners.GetByIdAsync(request.PartnerId, ct);
        if (partner is null)
        {
            return Result<IReadOnlyList<PartnerAssessmentRatingDto>>.NotFound();
        }

        // One query for every criterion the submission names. ListByIdsAsync is deliberately unfiltered by
        // IsActive and partner type, which is what lets the three refusals below stay distinguishable: a
        // filtered lookup would collapse "no such criterion", "retired" and "wrong type" into one absence.
        var criterionIds = request.Ratings.Select(r => r.AssessmentCriterionId).Distinct().ToList();
        var byId = (await criteria.ListByIdsAsync(criterionIds, ct)).ToDictionary(c => c.Id);

        var errors = new List<ValidationError>();
        for (var index = 0; index < request.Ratings.Count; index++)
        {
            if (Refuse(request.Ratings[index], index, byId, partner.PartnerTypeId) is { } error)
            {
                errors.Add(error);
            }
        }

        if (errors.Count > 0)
        {
            return Result<IReadOnlyList<PartnerAssessmentRatingDto>>.Invalid(errors);
        }

        // The factory raises one recorded event per rating with this timestamp; the domain reads no clock
        // itself. Taken once so every entry of a submission shares the instant it was submitted at.
        var nowUtc = timeProvider.GetUtcNow();

        // The criterion name travels with the event so the activity log can name the judgement. Read from the
        // dictionary this handler already built to validate the batch — the indexer is safe because Refuse has
        // just rejected every entry naming a criterion that is not in it. Loading it again in the log handler
        // would cost a query per entry to recover a value that is already in hand here.
        var ratings = request.Ratings
            .Select(item => PartnerAssessmentRating.Create(
                request.PartnerId,
                item.AssessmentCriterionId,
                byId[item.AssessmentCriterionId].Name,
                item.Score,
                item.Comment,
                request.RatedByUserId!.Value,
                nowUtc))
            .ToList();

        // One staging call for the submission, as every bulk create in this module does. Not only tidier: EF's
        // AddRange runs one change-detection pass where N separate Adds run N, which is the difference that
        // grows with the batch.
        await repository.AddRangeAsync(ratings, ct);

        // One lookup per reference kind for the whole batch, never one per rating: ResolveForListAsync already
        // distincts the ids it is handed.
        var referenceNames = await names.ResolveForListAsync(ratings, ct);

        IReadOnlyList<PartnerAssessmentRatingDto> dtos = ratings
            .Select(r => PartnerAssessmentRatingMappers.ToDto(r, referenceNames))
            .ToList();

        return Result<IReadOnlyList<PartnerAssessmentRatingDto>>.Success(dtos);
    }

    /// <summary>
    /// The three stateful rules, asked of a dictionary rather than the database, and addressed to the entry
    /// that broke them. The messages are the ones the single-rating handler used: they explain <em>why</em>
    /// each is refused, and the partner-type one guards against a per-criterion average grouped under a
    /// criterion that does not apply — a number that looks valid and describes nothing.
    /// </summary>
    private static ValidationError? Refuse(
        CreatePartnerAssessmentRatingItem item,
        int index,
        IReadOnlyDictionary<Guid, AssessmentCriterion> byId,
        Guid partnerTypeId)
    {
        var identifier = $"Ratings[{index}].{nameof(item.AssessmentCriterionId)}";

        if (!byId.TryGetValue(item.AssessmentCriterionId, out var criterion))
        {
            return new ValidationError
            {
                Identifier = identifier,
                ErrorMessage = $"Assessment criterion '{item.AssessmentCriterionId}' does not exist.",
            };
        }

        if (criterion.PartnerTypeId != partnerTypeId)
        {
            return new ValidationError
            {
                Identifier = identifier,
                ErrorMessage =
                    "The assessment criterion belongs to a different partner type than the partner being rated.",
            };
        }

        // Retirement means the criterion is no longer asked, and a rating is a new asking. Ratings already
        // recorded against it are untouched — they are historical fact.
        return criterion.IsActive
            ? null
            : new ValidationError
            {
                Identifier = identifier,
                ErrorMessage = "The assessment criterion has been retired and cannot receive new ratings.",
            };
    }

    private static Result<IReadOnlyList<PartnerAssessmentRatingDto>> Invalid(ValidationError error) =>
        Result<IReadOnlyList<PartnerAssessmentRatingDto>>.Invalid(error);
}
