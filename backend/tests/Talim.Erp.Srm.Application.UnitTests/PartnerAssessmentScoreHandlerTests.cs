using Ardalis.Result;
using Ardalis.Specification;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Commands.CreatePartnerAssessmentRating;
using Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Mappers;
using Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Queries.GetPartnerAssessmentScore;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Aggregates;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Aggregates;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The arithmetic. Two properties carry the weight: the overall is a macro average — each criterion once,
/// regardless of rating volume — and the score reads only recorded ratings, so the catalogue's current state
/// changes nobody's number.
/// </summary>
public class PartnerAssessmentScoreHandlerTests
{
    private readonly Mock<IPartnerAssessmentRatingRepository> _ratings = new();
    private readonly Mock<IPartnerRepository> _partners = new();
    private readonly Mock<IAssessmentCriterionRepository> _criteria = new();

    private readonly Partner _partner = PartnerTestData.ValidPartner();

    private static AssessmentCriterion Criterion(string name, Guid? partnerTypeId = null, bool active = true)
    {
        var criterion = AssessmentCriterion.Create(partnerTypeId ?? PartnerTestData.DefaultPartnerTypeId, name);
        if (!active)
        {
            criterion.Update(name, isActive: false);
        }

        return criterion;
    }

    public PartnerAssessmentScoreHandlerTests() =>
        _partners.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(_partner);

    /// <summary>Stubs the two criterion reads: the by-type list is what can be rated, the by-ids list resolves
    /// names for the whole union — including criteria the by-type list cannot reach.</summary>
    private void SetupCriteria(IEnumerable<AssessmentCriterion> active, params AssessmentCriterion[] all)
    {
        _criteria.Setup(r => r.ListAsync(
                It.IsAny<ISpecification<AssessmentCriterion>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(active.ToList());
        _criteria.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(all.ToList());
    }

    private void SetupAggregates(params CriterionRatingAggregate[] aggregates) =>
        _ratings.Setup(r => r.GetCriterionAveragesAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(aggregates.ToList());

    /// <summary>A resolver that names nothing, so every reference falls back to its id. These tests are about
    /// the arithmetic and the ratable flag, not about resolution.</summary>
    private static IPartnerAssessmentRatingReferenceNameResolver NoNames()
    {
        var resolver = new Mock<IPartnerAssessmentRatingReferenceNameResolver>();
        resolver.Setup(r => r.ResolveAsync(
                It.IsAny<Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates.PartnerAssessmentRating>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(PartnerAssessmentRatingReferenceNames.Empty);
        // Both members, because the create handler resolves a whole batch in one call and an unstubbed
        // Task-returning member answers null, which the mapper then dereferences.
        resolver.Setup(r => r.ResolveForListAsync(
                It.IsAny<IEnumerable<Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates.PartnerAssessmentRating>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(PartnerAssessmentRatingReferenceNames.Empty);
        return resolver.Object;
    }

    private async Task<PartnerAssessmentScoreDto> ScoreAsync()
    {
        var result = await new GetPartnerAssessmentScoreQueryHandler(
                _ratings.Object, _partners.Object, _criteria.Object)
            .Handle(new GetPartnerAssessmentScoreQuery(_partner.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        return result.Value;
    }

    /// <summary>The example the capability states: macro, not micro. Ten 5s and one 1 average to 3.00, not
    /// 4.64 — a criterion does not gain weight by being rated more often.</summary>
    [Fact]
    public async Task Overall_IsTheMeanOfCriterionMeans_NotOfRatings()
    {
        var communication = Criterion("Communication");
        var distribution = Criterion("Distribution");
        SetupCriteria([communication, distribution], communication, distribution);
        SetupAggregates(
            new CriterionRatingAggregate(communication.Id, 5m, 10),
            new CriterionRatingAggregate(distribution.Id, 1m, 1));

        var score = await ScoreAsync();

        Assert.Equal(3.00m, score.OverallScore);
        Assert.Equal(2, score.RatedCriterionCount);
    }

    [Fact]
    public async Task Overall_EqualsTheMeanOfTheListedAverages()
    {
        var a = Criterion("Alpha");
        var b = Criterion("Beta");
        var c = Criterion("Gamma");
        SetupCriteria([a, b, c], a, b, c);
        SetupAggregates(
            new CriterionRatingAggregate(a.Id, 3m, 3),
            new CriterionRatingAggregate(b.Id, 4m, 1),
            new CriterionRatingAggregate(c.Id, 5m, 2));

        var score = await ScoreAsync();

        var listed = score.Criteria.Where(i => i.AverageScore is not null).Select(i => i.AverageScore!.Value);
        Assert.Equal(Math.Round(listed.Average(), 2), score.OverallScore);
    }

    /// <summary>An unrated criterion is absent from the arithmetic — not a zero, and not a larger divisor.
    /// This is what keeps adding a criterion from silently lowering every partner of that type.</summary>
    [Fact]
    public async Task UnratedCriterion_DoesNotDragTheScoreDown()
    {
        var rated = Criterion("Communication");
        var unrated1 = Criterion("Distribution");
        var unrated2 = Criterion("Governance");
        SetupCriteria([rated, unrated1, unrated2], rated, unrated1, unrated2);
        SetupAggregates(new CriterionRatingAggregate(rated.Id, 5m, 1));

        var score = await ScoreAsync();

        Assert.Equal(5.00m, score.OverallScore);
        Assert.Equal(1, score.RatedCriterionCount);
        Assert.Equal(3, score.Criteria.Count);
        Assert.All(
            score.Criteria.Where(c => c.Criterion.Id != rated.Id.ToString()),
            c =>
            {
                Assert.Null(c.AverageScore);
                Assert.Equal(0, c.RatingCount);
                Assert.True(c.IsRatable);
            });
    }

    [Fact]
    public async Task PartnerWithNoRatings_HasNoScore()
    {
        var criterion = Criterion("Communication");
        SetupCriteria([criterion], criterion);
        SetupAggregates();

        var score = await ScoreAsync();

        Assert.Null(score.OverallScore);
        Assert.Equal(0, score.RatedCriterionCount);
        Assert.Single(score.Criteria);
    }

    /// <summary>Retirement stops the asking, not the counting.</summary>
    [Fact]
    public async Task RetiredCriterion_StillCounts_AndIsNotRatable()
    {
        var active = Criterion("Communication");
        var retired = Criterion("Governance", active: false);
        // The by-type active list cannot reach the retired one — it arrives through the aggregates.
        SetupCriteria([active], active, retired);
        SetupAggregates(
            new CriterionRatingAggregate(active.Id, 5m, 1),
            new CriterionRatingAggregate(retired.Id, 1m, 1));

        var score = await ScoreAsync();

        Assert.Equal(3.00m, score.OverallScore);
        var entry = Assert.Single(score.Criteria, c => c.Criterion.Id == retired.Id.ToString());
        Assert.False(entry.IsRatable);
        Assert.Equal(1.00m, entry.AverageScore);
        Assert.Equal(1, entry.RatingCount);
    }

    /// <summary>After a reclassification the old type's ratings stay in the score — the alternative is the
    /// score consulting the catalogue, which is the dependency this design refuses.</summary>
    [Fact]
    public async Task CriterionOfAnotherPartnerType_StillCounts_AndIsNotRatable()
    {
        var current = Criterion("Communication");
        var former = Criterion("Accountability", partnerTypeId: Guid.NewGuid());
        SetupCriteria([current], current, former);
        SetupAggregates(
            new CriterionRatingAggregate(current.Id, 4m, 2),
            new CriterionRatingAggregate(former.Id, 2m, 1));

        var score = await ScoreAsync();

        Assert.Equal(3.00m, score.OverallScore);
        var entry = Assert.Single(score.Criteria, c => c.Criterion.Id == former.Id.ToString());
        Assert.False(entry.IsRatable);
        Assert.Equal(2.00m, entry.AverageScore);
    }

    [Fact]
    public async Task Averages_AreRoundedToTwoDecimals()
    {
        var criterion = Criterion("Communication");
        SetupCriteria([criterion], criterion);
        // 2, 2, 5 → 3.0; 1, 2 → 1.5; an exact third to force the rounding: 10/3
        SetupAggregates(new CriterionRatingAggregate(criterion.Id, 10m / 3m, 3));

        var score = await ScoreAsync();

        Assert.Equal(3.33m, Assert.Single(score.Criteria).AverageScore);
        Assert.Equal(3.33m, score.OverallScore);
    }

    [Fact]
    public async Task Criteria_AreOrderedByName()
    {
        var gamma = Criterion("Gamma");
        var alpha = Criterion("Alpha");
        var beta = Criterion("Beta");
        SetupCriteria([gamma, alpha, beta], gamma, alpha, beta);
        SetupAggregates();

        var score = await ScoreAsync();

        Assert.Equal(["Alpha", "Beta", "Gamma"], score.Criteria.Select(c => c.Criterion.Name));
    }

    [Fact]
    public async Task UnknownPartner_ReturnsNotFound()
    {
        _partners.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Partner?)null);

        var result = await new GetPartnerAssessmentScoreQueryHandler(
                _ratings.Object, _partners.Object, _criteria.Object)
            .Handle(new GetPartnerAssessmentScoreQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    // ── IsRatable agrees with what recording accepts ─────────────────────────

    /// <summary>
    /// <c>IsRatable</c> restates a rule the create handler enforces. The duplication stays honest only while
    /// something fails when the two disagree, which is what this pair of assertions is for: the same criteria,
    /// through both paths, must reach the same verdict.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task IsRatable_AgreesWithWhatRecordingAccepts(bool ratable)
    {
        var criterion = ratable
            ? Criterion("Communication")
            : Criterion("Governance", active: false);

        SetupCriteria(ratable ? [criterion] : [], criterion);
        SetupAggregates(new CriterionRatingAggregate(criterion.Id, 3m, 1));

        var score = await ScoreAsync();
        Assert.Equal(ratable, Assert.Single(score.Criteria).IsRatable);

        var users = new Mock<IUserDirectory>();
        users.Setup(d => d.IsActiveUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // No criterion setup of its own: SetupCriteria above already stands the catalogue up through
        // ListByIdsAsync, which is the same unfiltered lookup the create handler now uses. Both paths reading
        // one stub is what makes "the two verdicts agree" an assertion rather than a coincidence.
        var ratingRepository = new Mock<IPartnerAssessmentRatingRepository>();
        ratingRepository
            .Setup(r => r.AddAsync(It.IsAny<PartnerAssessmentRating>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PartnerAssessmentRating r, CancellationToken _) => r);

        var recorded = await new CreatePartnerAssessmentRatingCommandHandler(
                ratingRepository.Object, _partners.Object, _criteria.Object, users.Object,
                // Named so ResolveAsync returns a bag rather than null — Mock.Of leaves a Task-returning
                // member answering null, which the mapper then dereferences.
                NoNames(), TimeProvider.System)
            .Handle(
                new CreatePartnerAssessmentRatingCommand(
                    _partner.Id,
                    [new CreatePartnerAssessmentRatingItem(criterion.Id, 5, null)],
                    Guid.NewGuid()),
                CancellationToken.None);

        Assert.Equal(ratable, recorded.IsSuccess);
    }
}
