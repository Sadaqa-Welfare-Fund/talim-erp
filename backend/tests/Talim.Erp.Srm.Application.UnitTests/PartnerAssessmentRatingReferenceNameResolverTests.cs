using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.PartnerAssessmentRatings.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Aggregates;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// Resolving a rating's two references. Three properties carry the weight: one lookup per kind for the whole
/// page, no filtering of any kind, and a missing row degrading to the id rather than failing the response.
/// </summary>
public class PartnerAssessmentRatingReferenceNameResolverTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 3, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid PartnerId = Guid.NewGuid();

    private readonly Mock<IUserDisplayNameDirectory> _users = new();
    private readonly Mock<IAssessmentCriterionRepository> _criteria = new();

    private PartnerAssessmentRatingReferenceNameResolver Resolver() => new(_users.Object, _criteria.Object);

    private static PartnerAssessmentRating Rating(Guid criterionId, Guid raterId) =>
        PartnerAssessmentRating.Create(PartnerId, criterionId, "Financial Controls", 5, null, raterId, Now);

    private void SetupCriteria(params AssessmentCriterion[] criteria) =>
        _criteria.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(criteria.ToList());

    private void SetupUsers(params (Guid Id, string Name)[] users) =>
        _users.Setup(d => d.GetDisplayNamesAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(users.ToDictionary(u => u.Id, u => u.Name));

    [Fact]
    public async Task Resolves_both_references()
    {
        var criterion = AssessmentCriterion.Create(Guid.NewGuid(), "Communication");
        var rater = Guid.NewGuid();
        SetupCriteria(criterion);
        SetupUsers((rater, "Ana Silva"));

        var names = await Resolver().ResolveAsync(Rating(criterion.Id, rater), CancellationToken.None);

        Assert.Equal("Communication", names.NameFor(criterion.Id));
        Assert.Equal("Ana Silva", names.NameFor(rater));
    }

    /// <summary>The reason the criterion lookup must not filter. A naive by-type or active-only resolver would
    /// return nothing here and the row would render with a GUID where a name belongs.</summary>
    [Fact]
    public async Task Resolves_a_retired_criterion()
    {
        var retired = AssessmentCriterion.Create(Guid.NewGuid(), "Governance");
        retired.Update("Governance", isActive: false);
        var rater = Guid.NewGuid();
        SetupCriteria(retired);
        SetupUsers((rater, "Ana Silva"));

        var names = await Resolver().ResolveAsync(Rating(retired.Id, rater), CancellationToken.None);

        Assert.Equal("Governance", names.NameFor(retired.Id));
    }

    /// <summary>The documented degradation: an id the local mirror has never seen renders as itself, so the
    /// read is visibly incomplete rather than a 500.</summary>
    [Fact]
    public async Task Unresolvable_author_degrades_to_the_id()
    {
        var criterion = AssessmentCriterion.Create(Guid.NewGuid(), "Communication");
        var stranger = Guid.NewGuid();
        SetupCriteria(criterion);
        SetupUsers();

        var names = await Resolver().ResolveAsync(Rating(criterion.Id, stranger), CancellationToken.None);

        Assert.Equal(stranger.ToString(), names.NameFor(stranger));
    }

    /// <summary>One lookup per kind for the whole page, and each asked only for the DISTINCT ids — which is the
    /// difference between two queries and forty.</summary>
    [Fact]
    public async Task Resolves_a_page_in_one_lookup_per_kind()
    {
        var communication = AssessmentCriterion.Create(Guid.NewGuid(), "Communication");
        var distribution = AssessmentCriterion.Create(Guid.NewGuid(), "Distribution");
        var ana = Guid.NewGuid();
        var bruno = Guid.NewGuid();

        List<Guid> criterionIdsAsked = [];
        List<Guid> raterIdsAsked = [];

        _criteria.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .Callback((IEnumerable<Guid> ids, CancellationToken _) => criterionIdsAsked.AddRange(ids))
            .ReturnsAsync([communication, distribution]);
        _users.Setup(d => d.GetDisplayNamesAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .Callback((IEnumerable<Guid> ids, CancellationToken _) => raterIdsAsked.AddRange(ids))
            .ReturnsAsync(new Dictionary<Guid, string> { [ana] = "Ana", [bruno] = "Bruno" });

        // Ten rows over two criteria and two raters.
        var page = Enumerable.Range(0, 10)
            .Select(i => Rating(i % 2 == 0 ? communication.Id : distribution.Id, i % 2 == 0 ? ana : bruno))
            .ToList();

        var names = await Resolver().ResolveForListAsync(page, CancellationToken.None);

        _criteria.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Once);
        _users.Verify(
            d => d.GetDisplayNamesAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Once);

        Assert.Equal(2, criterionIdsAsked.Count);
        Assert.Equal(2, raterIdsAsked.Count);
        Assert.Equal("Communication", names.NameFor(communication.Id));
        Assert.Equal("Bruno", names.NameFor(bruno));
    }

    [Fact]
    public async Task An_empty_page_queries_nothing()
    {
        var names = await Resolver().ResolveForListAsync([], CancellationToken.None);

        Assert.Same(PartnerAssessmentRatingReferenceNames.Empty, names);
        _criteria.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
        _users.Verify(
            d => d.GetDisplayNamesAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
