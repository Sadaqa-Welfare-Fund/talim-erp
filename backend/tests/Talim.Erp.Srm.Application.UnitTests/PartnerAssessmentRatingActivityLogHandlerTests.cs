using Moq;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Events;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Events;
using Talim.Erp.Srm.Domain.Partners.Aggregates;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The two rating events append rows to the <em>partner's</em> log, though a different aggregate raises them.
/// Each writes exactly one row, naming the criterion and the score, so a reader learns which judgement moved
/// without opening the rating.
/// </summary>
public class PartnerAssessmentRatingActivityLogHandlerTests
{
    private static readonly DateTimeOffset Occurred = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly Guid _partnerId = Guid.NewGuid();
    private readonly Guid _criterionId = Guid.NewGuid();
    private readonly Mock<IPartnerActivityLogRepository> _repository = new();
    private PartnerActivityLog? _written;

    public PartnerAssessmentRatingActivityLogHandlerTests()
    {
        _repository
            .Setup(r => r.AddAsync(It.IsAny<PartnerActivityLog>(), It.IsAny<CancellationToken>()))
            .Callback<PartnerActivityLog, CancellationToken>((log, _) => _written = log)
            .ReturnsAsync((PartnerActivityLog log, CancellationToken _) => log);
    }

    private PartnerActivityLog AssertSingleRow(string action)
    {
        _repository.Verify(
            r => r.AddAsync(It.IsAny<PartnerActivityLog>(), It.IsAny<CancellationToken>()), Times.Once);
        Assert.NotNull(_written);
        Assert.Equal(_partnerId, _written!.PartnerId);
        Assert.Equal(action, _written.Action);
        Assert.Equal(Occurred, _written.OccurredOnUtc);
        return _written;
    }

    private Task RecordAsync(string criterionName = "Financial Controls", int score = 4) =>
        new PartnerAssessmentRatingRecordedActivityLogHandler(_repository.Object)
            .Handle(
                new PartnerAssessmentRatingRecordedDomainEvent(
                    _partnerId, _criterionId, criterionName, score, Occurred),
                CancellationToken.None)
            .AsTask();

    private Task RetractAsync(string? criterionName = "Financial Controls", int score = 4) =>
        new PartnerAssessmentRatingRetractedActivityLogHandler(_repository.Object)
            .Handle(
                new PartnerAssessmentRatingRetractedDomainEvent(
                    _partnerId, _criterionId, criterionName, score, Occurred),
                CancellationToken.None)
            .AsTask();

    [Fact]
    public async Task Recorded_WritesOneRowNamingTheCriterionAndScore()
    {
        await RecordAsync("Financial Controls", 4);

        var row = AssertSingleRow("AssessmentRatingRecorded");

        Assert.Contains("Financial Controls", row.Description, StringComparison.Ordinal);
        Assert.Contains("4/5", row.Description, StringComparison.Ordinal);
    }

    /// <summary>A retraction reads as a withdrawal of the score that was given, not as a fresh judgement — the
    /// distinction is the whole point of keeping the row.</summary>
    [Fact]
    public async Task Retracted_WritesOneRowReadingAsAWithdrawal()
    {
        await RetractAsync("Financial Controls", 4);

        var row = AssertSingleRow("AssessmentRatingRetracted");

        Assert.Contains("Financial Controls", row.Description, StringComparison.Ordinal);
        Assert.Contains("was 4/5", row.Description, StringComparison.Ordinal);
        Assert.StartsWith("Retracted", row.Description, StringComparison.Ordinal);
    }

    /// <summary>An unresolved criterion says less rather than saying something invented. The row is still
    /// written: losing the record of a withdrawal would be worse than losing the criterion's name.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Retracted_WithoutACriterionName_StillWritesTheRow(string? criterionName)
    {
        await RetractAsync(criterionName, 4);

        var row = AssertSingleRow("AssessmentRatingRetracted");

        Assert.Contains("was 4/5", row.Description, StringComparison.Ordinal);
        Assert.DoesNotContain("''", row.Description, StringComparison.Ordinal);
    }

    /// <summary>The description is prose composed once and stored; the score's own bound supplies the
    /// denominator, so a change to the scale cannot leave the log claiming a scale nobody uses.</summary>
    [Fact]
    public async Task Recorded_DenominatorIsTheDeclaredMaximum()
    {
        await RecordAsync("Delivery", Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates
            .PartnerAssessmentRating.MaxRating);

        var row = AssertSingleRow("AssessmentRatingRecorded");

        Assert.Contains("5/5", row.Description, StringComparison.Ordinal);
    }
}
