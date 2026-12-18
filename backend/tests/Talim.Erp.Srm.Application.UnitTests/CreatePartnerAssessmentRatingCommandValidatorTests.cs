using Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Commands.CreatePartnerAssessmentRating;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The shape rules, at their boundaries. Two are worth pinning above the rest: the conditional comment rule,
/// the only cross-field validation in the slice, whose threshold is a product judgement that has to move in one
/// place if it moves at all; and the <em>indexed</em> property paths, which are the entire mechanism a client
/// uses to put a message on the field that caused it. A rule that fires correctly under the wrong path is a
/// rule the form cannot render.
/// </summary>
public class CreatePartnerAssessmentRatingCommandValidatorTests
{
    private readonly CreatePartnerAssessmentRatingCommandValidator _validator = new();

    private static CreatePartnerAssessmentRatingItem Item(
        int score = 5, string? comment = null, Guid? criterionId = null) =>
        new(criterionId ?? Guid.NewGuid(), score, comment);

    /// <summary>A submission of one entry — the single-rating case, which is a batch of one and nothing else.</summary>
    private static CreatePartnerAssessmentRatingCommand Command(int score = 5, string? comment = null) =>
        Batch(Item(score, comment));

    private static CreatePartnerAssessmentRatingCommand Batch(params CreatePartnerAssessmentRatingItem[] items) =>
        new(Guid.NewGuid(), items, Guid.NewGuid());

    private bool IsValid(CreatePartnerAssessmentRatingCommand command) => _validator.Validate(command).IsValid;

    private bool FailsOn(CreatePartnerAssessmentRatingCommand command, string property) =>
        _validator.Validate(command).Errors.Any(e => e.PropertyName == property);

    // ── Per-entry rules, addressed to the entry ─────────────────────────────────

    [Theory]
    [InlineData(PartnerAssessmentRating.MinRating)]
    [InlineData(PartnerAssessmentRating.LowScoreCommentThreshold)]
    public void LowScoreWithoutComment_IsRejected(int score)
    {
        Assert.True(FailsOn(Command(score), "Ratings[0].Comment"));
        Assert.True(FailsOn(Command(score, "   "), "Ratings[0].Comment"));
    }

    [Theory]
    [InlineData(PartnerAssessmentRating.MinRating)]
    [InlineData(PartnerAssessmentRating.LowScoreCommentThreshold)]
    public void LowScoreWithComment_IsAccepted(int score)
    {
        Assert.True(IsValid(Command(score, "three unanswered emails")));
    }

    /// <summary>The boundary in the other direction: one above the threshold needs no evidence.</summary>
    [Fact]
    public void FirstScoreAboveTheThreshold_NeedsNoComment()
    {
        Assert.True(IsValid(Command(PartnerAssessmentRating.LowScoreCommentThreshold + 1)));
    }

    [Fact]
    public void HighScoreWithoutComment_IsAccepted()
    {
        Assert.True(IsValid(Command(PartnerAssessmentRating.MaxRating)));
    }

    [Theory]
    [InlineData(PartnerAssessmentRating.MinRating - 1)]
    [InlineData(PartnerAssessmentRating.MaxRating + 1)]
    public void ScoreOutOfRange_IsRejected(int score)
    {
        Assert.True(FailsOn(Command(score, "evidence"), "Ratings[0].Score"));
    }

    [Fact]
    public void OverLengthComment_IsRejected()
    {
        var tooLong = new string('x', PartnerAssessmentRating.MaxCommentLength + 1);

        Assert.True(FailsOn(Command(5, tooLong), "Ratings[0].Comment"));
    }

    [Fact]
    public void CommentAtTheMaximum_IsAccepted()
    {
        Assert.True(IsValid(Command(5, new string('x', PartnerAssessmentRating.MaxCommentLength))));
    }

    [Fact]
    public void EmptyCriterionReference_IsRejected()
    {
        Assert.True(FailsOn(
            Batch(Item(criterionId: Guid.Empty)), "Ratings[0].AssessmentCriterionId"));
    }

    // ── Submission-level rules ──────────────────────────────────────────────────

    /// <summary>A caller with no mirrored local user cannot record a judgement under nobody.</summary>
    [Fact]
    public void UnresolvedAuthor_IsRejected()
    {
        Assert.True(FailsOn(
            new CreatePartnerAssessmentRatingCommand(Guid.NewGuid(), [Item()], null),
            nameof(CreatePartnerAssessmentRatingCommand.RatedByUserId)));

        Assert.True(FailsOn(
            new CreatePartnerAssessmentRatingCommand(Guid.NewGuid(), [Item()], Guid.Empty),
            nameof(CreatePartnerAssessmentRatingCommand.RatedByUserId)));
    }

    [Fact]
    public void EmptyPartnerReference_IsRejected()
    {
        Assert.True(FailsOn(
            new CreatePartnerAssessmentRatingCommand(Guid.Empty, [Item()], Guid.NewGuid()),
            nameof(CreatePartnerAssessmentRatingCommand.PartnerId)));
    }

    // ── The batch itself ────────────────────────────────────────────────────────

    [Fact]
    public void BatchOfSeveralValidEntries_IsAccepted()
    {
        Assert.True(IsValid(Batch(Item(5), Item(4), Item(1, "missed two deadlines"))));
    }

    /// <summary>An empty submission is a bad request, not a successful recording of nothing.</summary>
    [Fact]
    public void EmptyBatch_IsRejected()
    {
        Assert.True(FailsOn(Batch(), nameof(CreatePartnerAssessmentRatingCommand.Ratings)));
    }

    [Fact]
    public void NullBatch_IsRejected()
    {
        Assert.True(FailsOn(
            new CreatePartnerAssessmentRatingCommand(Guid.NewGuid(), null!, Guid.NewGuid()),
            nameof(CreatePartnerAssessmentRatingCommand.Ratings)));
    }

    /// <summary>
    /// The reason indexing exists. A form of twenty criteria that learns only "a comment is required" has been
    /// told everything except where to type, so each message must name its own entry — and a second failure
    /// must not be swallowed by the first.
    /// </summary>
    [Fact]
    public void EveryFailingEntry_IsReportedAgainstItsOwnIndex()
    {
        var result = _validator.Validate(Batch(
            Item(5),                                              // 0: fine
            Item(PartnerAssessmentRating.MaxRating + 1, "why"),   // 1: score out of range
            Item(PartnerAssessmentRating.LowScoreCommentThreshold))); // 2: low score, no comment

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == "Ratings[1].Score");
        Assert.Contains(result.Errors, e => e.PropertyName == "Ratings[2].Comment");
        Assert.DoesNotContain(result.Errors, e => e.PropertyName.StartsWith("Ratings[0]", StringComparison.Ordinal));
    }

    // ── One criterion, one judgement per submission ─────────────────────────────

    [Fact]
    public void SameCriterionTwiceInOneBatch_IsRejected()
    {
        var criterionId = Guid.NewGuid();

        Assert.True(FailsOn(
            Batch(Item(5, criterionId: criterionId), Item(2, "slipped", criterionId)),
            nameof(CreatePartnerAssessmentRatingCommand.Ratings)));
    }

    /// <summary>The message names the offending criterion: "something is repeated" on a twenty-entry payload
    /// leaves the client to find which, the same gap indexing closed for the per-entry rules.</summary>
    [Fact]
    public void RepeatedCriterionMessage_NamesTheCriterion()
    {
        var criterionId = Guid.NewGuid();

        var result = _validator.Validate(
            Batch(Item(5, criterionId: criterionId), Item(4, criterionId: criterionId)));

        Assert.Contains(result.Errors, e => e.ErrorMessage.Contains(criterionId.ToString(), StringComparison.Ordinal));
    }

    [Fact]
    public void DistinctCriteria_AreAccepted()
    {
        Assert.True(IsValid(Batch(Item(5), Item(5), Item(5))));
    }

    /// <summary>
    /// The rule constrains one payload, not the stored data. Rating the same criterion again in a *later*
    /// submission is the feature, so nothing here may be read as a uniqueness constraint — a second command
    /// naming a criterion an earlier one already used is valid, and this validator cannot even see the first.
    /// </summary>
    [Fact]
    public void SameCriterionInASeparateSubmission_IsAccepted()
    {
        var criterionId = Guid.NewGuid();

        Assert.True(IsValid(Batch(Item(5, criterionId: criterionId))));
        Assert.True(IsValid(Batch(Item(2, "regressed", criterionId))));
    }
}
