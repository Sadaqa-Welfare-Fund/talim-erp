using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Events;

namespace Talim.Erp.Srm.Domain.UnitTests;

public class PartnerAssessmentRatingTests
{
    private static readonly Guid PartnerId = Guid.NewGuid();
    private static readonly Guid CriterionId = Guid.NewGuid();
    private static readonly Guid RaterId = Guid.NewGuid();

    /// <summary>The criterion's name, which the aggregate carries into its events and stores nowhere.</summary>
    private const string CriterionName = "Financial Controls";

    /// <summary>The domain reads no clock, so every factory call supplies one. Fixed because nothing here
    /// asserts on it — it only reaches the recorded domain event's timestamp.</summary>
    private static readonly DateTimeOffset Now = new(2026, 8, 2, 12, 0, 0, TimeSpan.Zero);

    private static PartnerAssessmentRating Create(int score = 5, string? comment = null) =>
        PartnerAssessmentRating.Create(PartnerId, CriterionId, CriterionName, score, comment, RaterId, Now);

    [Fact]
    public void Create_KeepsEveryReference()
    {
        var rating = Create(score: 4, comment: "  delivered on time  ");

        Assert.Equal(PartnerId, rating.PartnerId);
        Assert.Equal(CriterionId, rating.AssessmentCriterionId);
        Assert.Equal(RaterId, rating.RatedByUserId);
        Assert.Equal(4, rating.Score);
        Assert.Equal("delivered on time", rating.Comment);
    }

    [Theory]
    [InlineData(PartnerAssessmentRating.MinRating)]
    [InlineData(3)]
    [InlineData(PartnerAssessmentRating.MaxRating)]
    public void Create_AcceptsScoresInRange(int score)
    {
        var rating = Create(score, comment: "evidence");

        Assert.Equal(score, rating.Score);
    }

    [Theory]
    [InlineData(PartnerAssessmentRating.MinRating - 1)]
    [InlineData(PartnerAssessmentRating.MaxRating + 1)]
    [InlineData(-3)]
    public void Create_RejectsScoreOutOfRange(int score)
    {
        Assert.ThrowsAny<ArgumentException>(() => Create(score, comment: "evidence"));
    }

    /// <summary>The invariant is guarded here as well as validated, so it holds for any caller — the validator
    /// only decides whether the violation reads as a 400 or a 500.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(PartnerAssessmentRating.LowScoreCommentThreshold)]
    public void Create_LowScoreWithoutComment_Throws(int score)
    {
        Assert.ThrowsAny<ArgumentException>(() => Create(score));
        Assert.ThrowsAny<ArgumentException>(() => Create(score, comment: "   "));
    }

    [Fact]
    public void Create_LowScoreWithComment_Succeeds()
    {
        var rating = Create(score: 1, comment: "three unanswered emails");

        Assert.Equal(1, rating.Score);
        Assert.Equal("three unanswered emails", rating.Comment);
    }

    [Fact]
    public void Create_HighScoreWithoutComment_Succeeds()
    {
        var rating = Create(score: PartnerAssessmentRating.LowScoreCommentThreshold + 1);

        Assert.Null(rating.Comment);
    }

    /// <summary>"No comment" has one representation, so a blank never reaches the column as an empty string.</summary>
    [Fact]
    public void Create_BlankCommentOnHighScore_StoresNull()
    {
        Assert.Null(Create(score: 5, comment: "   ").Comment);
        Assert.Null(Create(score: 5, comment: null).Comment);
    }

    [Fact]
    public void Create_OverLengthComment_Throws()
    {
        var tooLong = new string('x', PartnerAssessmentRating.MaxCommentLength + 1);

        Assert.ThrowsAny<ArgumentException>(() => Create(score: 5, comment: tooLong));
    }

    [Fact]
    public void Create_CommentAtMaximum_Succeeds()
    {
        var atMax = new string('x', PartnerAssessmentRating.MaxCommentLength);

        Assert.Equal(atMax, Create(score: 5, comment: atMax).Comment);
    }

    [Fact]
    public void Create_RejectsDefaultIds()
    {
        Assert.ThrowsAny<ArgumentException>(() =>
            PartnerAssessmentRating.Create(Guid.Empty, CriterionId, CriterionName, 5, null, RaterId, Now));
        Assert.ThrowsAny<ArgumentException>(() =>
            PartnerAssessmentRating.Create(PartnerId, Guid.Empty, CriterionName, 5, null, RaterId, Now));
        Assert.ThrowsAny<ArgumentException>(() =>
            PartnerAssessmentRating.Create(PartnerId, CriterionId, CriterionName, 5, null, Guid.Empty, Now));
    }

    /// <summary>The name reaches the log through the event and is the only description a reader gets of what was
    /// judged, so a blank one is refused where a blank comment is merely normalised.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_RejectsBlankCriterionName(string? criterionName)
    {
        Assert.ThrowsAny<ArgumentException>(() =>
            PartnerAssessmentRating.Create(PartnerId, CriterionId, criterionName!, 5, null, RaterId, Now));
    }

    /// <summary>The recorded event describes the act, not merely its subject: a consumer that does not read the
    /// ratings — the activity log — must be able to name the judgement from the event alone.</summary>
    [Fact]
    public void Create_RaisesRecordedEventCarryingTheJudgement()
    {
        var rating = Create(score: 4, comment: "delivered on time");

        var recorded = Assert.Single(rating.DomainEvents.OfType<PartnerAssessmentRatingRecordedDomainEvent>());

        Assert.Equal(PartnerId, recorded.PartnerId);
        Assert.Equal(CriterionId, recorded.AssessmentCriterionId);
        Assert.Equal(CriterionName, recorded.CriterionName);
        Assert.Equal(4, recorded.Score);
        Assert.Equal(Now, recorded.OccurredOnUtc);
    }

    /// <summary>The name is trimmed on the way into the event: the log stores the description verbatim, so a
    /// stray space would be preserved forever in prose nobody can edit.</summary>
    [Fact]
    public void Create_TrimsTheCriterionNameIntoTheEvent()
    {
        var rating = PartnerAssessmentRating.Create(
            PartnerId, CriterionId, "  Financial Controls  ", 5, null, RaterId, Now);

        var recorded = Assert.Single(rating.DomainEvents.OfType<PartnerAssessmentRatingRecordedDomainEvent>());

        Assert.Equal("Financial Controls", recorded.CriterionName);
    }

    /// <summary>
    /// Append-only is enforced by absence of surface. If an <c>Update</c>, a <c>SetScore</c> or a
    /// <c>SetComment</c> ever appears, this fails and the decision gets re-made deliberately instead of by
    /// accident.
    /// <para>
    /// <c>IsSpecialName</c> excludes the compiler-generated property accessors, which are public instance
    /// methods declared on the type like any other. The soft delete is inherited from
    /// <c>SoftDeletableEntity</c> and applied by the interceptor, never by domain code here.
    /// </para>
    /// <para>
    /// <strong>The allow-list.</strong> <c>Retract</c> is permitted by name, and only by name. It changes no
    /// state — it registers the domain event that makes the partner's stored score recompute, which nothing
    /// else can do because the interceptor rewrites <c>Remove()</c> into an update without running domain code.
    /// Naming it rather than relaxing the rule is what keeps the tripwire: a second method, whatever it is
    /// called, still fails this.
    /// </para>
    /// </summary>
    [Fact]
    public void Aggregate_ExposesNoMutatorBeyondTheRetractionMarker()
    {
        string[] permitted = [nameof(PartnerAssessmentRating.Retract)];

        var mutators = typeof(PartnerAssessmentRating)
            .GetMethods()
            .Where(m => m.DeclaringType == typeof(PartnerAssessmentRating)
                        && !m.IsStatic
                        && m.IsPublic
                        && !m.IsSpecialName)
            .Select(m => m.Name)
            .Except(permitted)
            .ToList();

        Assert.Empty(mutators);
    }

    /// <summary>The marker earns its exception only while it stays a marker: it must leave the judgement
    /// exactly as it was.</summary>
    [Fact]
    public void Retract_ChangesNoState()
    {
        var rating = Create(score: 4, comment: "delivered late");

        rating.Retract(Now, CriterionName);

        Assert.Equal(4, rating.Score);
        Assert.Equal("delivered late", rating.Comment);
        Assert.Equal(PartnerId, rating.PartnerId);
        Assert.Equal(CriterionId, rating.AssessmentCriterionId);
        Assert.False(rating.IsDeleted);
    }

    /// <summary>The criterion and the score come off the aggregate, which is the only place they still exist by
    /// the time the row is soft-deleted; only the name is the caller's to supply.</summary>
    [Fact]
    public void Retract_RaisesRetractedEventCarryingTheWithdrawnJudgement()
    {
        var rating = Create(score: 4, comment: "delivered late");

        rating.Retract(Now, CriterionName);

        var retracted = Assert.Single(rating.DomainEvents.OfType<PartnerAssessmentRatingRetractedDomainEvent>());

        Assert.Equal(PartnerId, retracted.PartnerId);
        Assert.Equal(CriterionId, retracted.AssessmentCriterionId);
        Assert.Equal(CriterionName, retracted.CriterionName);
        Assert.Equal(4, retracted.Score);
        Assert.Equal(Now, retracted.OccurredOnUtc);
    }

    /// <summary>An unresolvable name is carried as absent rather than refused: the aggregate holds the criterion's
    /// id and never its name, so it has nothing to check the value against, and a retraction is not worth failing
    /// over a missing adjective.</summary>
    [Fact]
    public void Retract_AcceptsAnUnresolvedCriterionName()
    {
        var rating = Create(score: 4, comment: "delivered late");

        rating.Retract(Now, criterionName: null);

        var retracted = Assert.Single(rating.DomainEvents.OfType<PartnerAssessmentRatingRetractedDomainEvent>());

        Assert.Null(retracted.CriterionName);
        Assert.Equal(4, retracted.Score);
    }
}
