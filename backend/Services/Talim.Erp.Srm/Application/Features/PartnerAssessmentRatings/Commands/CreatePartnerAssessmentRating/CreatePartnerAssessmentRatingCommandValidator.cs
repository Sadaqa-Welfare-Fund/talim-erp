using FluentValidation;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates;

namespace Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Commands.CreatePartnerAssessmentRating;

/// <summary>
/// Shape only, for one entry of a submission. The aggregate guards the same rules by throwing; validating here
/// turns a bad payload into a 400 naming the field instead of a 500. Every bound is read from the aggregate's
/// declaration rather than written as a literal — <c>stored-value-bounds</c> requires the single declaration,
/// and a rating range that exists in two places is exactly the defect this feature cannot afford.
/// <para>
/// Applied through <c>RuleForEach</c>, so every message it produces is addressed to the entry that caused it —
/// <c>Ratings[2].Comment</c> rather than <c>Comment</c>. On a form of twenty criteria, "a score of 2 or below
/// requires a comment" without an index tells the user everything except where to type.
/// </para>
/// </summary>
public sealed class CreatePartnerAssessmentRatingItemValidator
    : AbstractValidator<CreatePartnerAssessmentRatingItem>
{
    public CreatePartnerAssessmentRatingItemValidator()
    {
        RuleFor(r => r.AssessmentCriterionId).NotEmpty();

        RuleFor(r => r.Score)
            .InclusiveBetween(PartnerAssessmentRating.MinRating, PartnerAssessmentRating.MaxRating);

        RuleFor(r => r.Comment)
            .MaximumLength(PartnerAssessmentRating.MaxCommentLength);

        // The evidence rule: a low score has to say why. Conditional rather than always-on because the family
        // demands a reason where an action is negative and leaves it optional on the happy path.
        RuleFor(r => r.Comment)
            .NotEmpty()
            .When(r => r.Score >= PartnerAssessmentRating.MinRating
                       && r.Score <= PartnerAssessmentRating.LowScoreCommentThreshold)
            .WithMessage(
                $"A score of {PartnerAssessmentRating.LowScoreCommentThreshold} or below requires a comment.");
    }
}

/// <summary>
/// Shape of the submission as a whole: it names a partner and an author, carries at least one entry, and does
/// not judge one criterion twice. Each entry is then validated on its own terms by
/// <see cref="CreatePartnerAssessmentRatingItemValidator"/>.
/// <para>
/// Whether the partner exists, whether each criterion is active and belongs to that partner's type, and whether
/// the author is an active user all need a query, so they are stateful and live in the handler — which owes the
/// same index on its own refusals.
/// </para>
/// </summary>
public sealed class CreatePartnerAssessmentRatingCommandValidator
    : AbstractValidator<CreatePartnerAssessmentRatingCommand>
{
    public CreatePartnerAssessmentRatingCommandValidator()
    {
        RuleFor(c => c.PartnerId).NotEmpty();

        RuleFor(c => c.RatedByUserId)
            .NotNull()
            .NotEqual(Guid.Empty)
            .WithMessage("The request does not resolve to a local user, so no rating can be attributed.");

        // An empty submission is a bad request, not a successful recording of nothing. NotNull is separate so a
        // missing `ratings` property fails here rather than throwing inside the rules below.
        RuleFor(c => c.Ratings)
            .NotNull()
            .NotEmpty()
            .WithMessage("A submission must carry at least one rating.");

        RuleForEach(c => c.Ratings)
            .SetValidator(new CreatePartnerAssessmentRatingItemValidator());

        // One criterion, one judgement per submission. This does NOT constrain the stored data: a partner may
        // be rated on the same criterion any number of times across requests, and no uniqueness exists on
        // (PartnerId, AssessmentCriterionId). It constrains one payload, because a form has one field per
        // criterion — so two entries naming the same one is a client defect, and honouring it would record two
        // contradictory judgements from a single act, both counting toward that criterion's average.
        //
        // Deliberately unlike CreateAssessmentCriteriaCommand, which silently skips its in-payload duplicates:
        // a repeated catalogue name is noise to drop, a dropped rating is a score the user believes they gave.
        // The message names the offending ids rather than only the rule: "a criterion is repeated" on a
        // twenty-entry payload leaves the client to find which, which is the same gap indexing closed for the
        // per-entry rules.
        RuleFor(c => c.Ratings)
            .Must(ratings => RepeatedCriteria(ratings).Count == 0)
            .When(c => c.Ratings is { Count: > 0 })
            .WithMessage(c =>
                $"Assessment criterion {string.Join(", ", RepeatedCriteria(c.Ratings))} appears more than once " +
                "in this submission. Each criterion may be rated once per submission.");
    }

    private static IReadOnlyList<Guid> RepeatedCriteria(
        IReadOnlyList<CreatePartnerAssessmentRatingItem> ratings) =>
        ratings
            .GroupBy(r => r.AssessmentCriterionId)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();
}
