using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Partners.Queries.GetPartnerStatistics;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Enums;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// What the handler adds on top of the repository's raw counts: the closed axes' missing members, the open axes'
/// order, and the catalogue names. That the counts themselves are right is settled in the infrastructure tests,
/// against real Postgres.
/// </summary>
public class PartnerStatisticsHandlerTests
{
    private static readonly Guid Ngo = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Foundation = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Sanctions = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private readonly Mock<IPartnerRepository> _repository = new();
    private readonly Mock<IPartnerTypeRepository> _partnerTypes = new();
    private readonly Mock<IRedFlagRepository> _redFlags = new();
    private readonly Mock<ICountryRepository> _countries = new();

    private GetPartnerStatisticsQueryHandler Handler(PartnerStatisticCounts counts)
    {
        _repository.Setup(r => r.GetStatisticsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(counts);

        _partnerTypes
            .Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([Named(PartnerType.Create("NGO"), Ngo), Named(PartnerType.Create("Foundation"), Foundation)]);
        _redFlags
            .Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([Named(RedFlag.Create("Sanctions"), Sanctions)]);
        _countries
            .Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        return new GetPartnerStatisticsQueryHandler(
            _repository.Object, _partnerTypes.Object, _redFlags.Object, _countries.Object);
    }

    /// <summary>Catalogue ids are database-assigned, so a fake needs the id forced to a known value.</summary>
    private static T Named<T>(T row, Guid id)
    {
        typeof(T).GetProperty("Id")!.SetValue(row, id);
        return row;
    }

    private static PartnerStatisticCounts Counts(
        int total = 0,
        int flagged = 0,
        int mouSigned = 0,
        int approved = 0,
        IReadOnlyDictionary<PartnerStatus, int>? byStatus = null,
        IReadOnlyDictionary<RiskLevel, int>? byRiskLevel = null,
        IReadOnlyDictionary<DueDiligenceStatus, int>? byDueDiligence = null,
        IReadOnlyDictionary<Guid, int>? byType = null,
        IReadOnlyDictionary<Guid, int>? withRedFlag = null) =>
        new(total, flagged, mouSigned, approved,
            byStatus ?? new Dictionary<PartnerStatus, int>(),
            byRiskLevel ?? new Dictionary<RiskLevel, int>(),
            byDueDiligence ?? new Dictionary<DueDiligenceStatus, int>(),
            byType ?? new Dictionary<Guid, int>(),
            withRedFlag ?? new Dictionary<Guid, int>(),
            new Dictionary<Guid, int>());

    [Fact]
    public async Task Closed_axes_carry_every_member_in_member_order()
    {
        var handler = Handler(Counts(
            total: 5,
            byStatus: new Dictionary<PartnerStatus, int> { [PartnerStatus.Active] = 5 },
            byRiskLevel: new Dictionary<RiskLevel, int> { [RiskLevel.High] = 5 },
            byDueDiligence: new Dictionary<DueDiligenceStatus, int> { [DueDiligenceStatus.Approved] = 5 }));

        var result = await handler.Handle(new GetPartnerStatisticsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(["Draft", "Active", "Suspended", "Archived"], result.Value.ByStatus.Select(b => b.Id));
        // Unassessed leads the axis, not trails it: its member value is 0, and a closed axis renders in member
        // order. "Partners nobody has rated" is the first bucket a reader should meet, not a footnote after
        // Critical.
        Assert.Equal(
            ["Unassessed", "Low", "Medium", "High", "Critical"],
            result.Value.ByRiskLevel.Select(b => b.Id));
        Assert.Equal(
            ["NotStarted", "InProgress", "Approved", "Rejected"],
            result.Value.ByDueDiligenceStatus.Select(b => b.Id));

        Assert.Equal([0, 5, 0, 0], result.Value.ByStatus.Select(b => b.Count));
    }

    [Fact]
    public async Task Open_axes_carry_only_values_in_use_ordered_by_count()
    {
        var handler = Handler(Counts(
            total: 9,
            byType: new Dictionary<Guid, int> { [Ngo] = 3, [Foundation] = 6 }));

        var result = await handler.Handle(new GetPartnerStatisticsQuery(), CancellationToken.None);

        // Largest first, and named from the catalogue.
        Assert.Equal(["Foundation", "NGO"], result.Value.ByType.Select(b => b.Name));
        Assert.Equal([6, 3], result.Value.ByType.Select(b => b.Count));
        Assert.Equal(Foundation.ToString(), result.Value.ByType[0].Id);
    }

    [Fact]
    public async Task An_unnamed_catalogue_value_keeps_its_count()
    {
        var unknown = Guid.NewGuid();
        var handler = Handler(Counts(total: 2, byType: new Dictionary<Guid, int> { [unknown] = 2 }));

        var result = await handler.Handle(new GetPartnerStatisticsQuery(), CancellationToken.None);

        // The catalogue lookup returned nothing for this id. Dropping the bucket would change what the numbers
        // add up to; falling back to the id keeps the count and makes the gap visible.
        var bucket = Assert.Single(result.Value.ByType);
        Assert.Equal(unknown.ToString(), bucket.Id);
        Assert.Equal(unknown.ToString(), bucket.Name);
        Assert.Equal(2, bucket.Count);
    }

    [Fact]
    public async Task Scalars_pass_through_untouched()
    {
        var handler = Handler(Counts(total: 100, flagged: 7, mouSigned: 62, approved: 48));

        var result = await handler.Handle(new GetPartnerStatisticsQuery(), CancellationToken.None);

        Assert.Equal(100, result.Value.Total);
        Assert.Equal(7, result.Value.Flagged);
        Assert.Equal(62, result.Value.MouSigned);
        Assert.Equal(48, result.Value.ApprovedForNewProjects);
    }

    [Fact]
    public async Task Approval_and_due_diligence_are_reported_independently()
    {
        // One partner, due diligence Approved, approval revoked: the case the two fields exist to distinguish.
        var handler = Handler(Counts(
            total: 1,
            approved: 0,
            byDueDiligence: new Dictionary<DueDiligenceStatus, int> { [DueDiligenceStatus.Approved] = 1 }));

        var result = await handler.Handle(new GetPartnerStatisticsQuery(), CancellationToken.None);

        Assert.Equal(0, result.Value.ApprovedForNewProjects);
        Assert.Equal(1, result.Value.ByDueDiligenceStatus.Single(b => b.Id == "Approved").Count);
    }

    [Fact]
    public async Task An_empty_module_still_returns_every_closed_member()
    {
        var handler = Handler(Counts());

        var result = await handler.Handle(new GetPartnerStatisticsQuery(), CancellationToken.None);

        Assert.Equal(0, result.Value.Total);
        Assert.Equal(4, result.Value.ByStatus.Count);
        Assert.All(result.Value.ByStatus, b => Assert.Equal(0, b.Count));
        Assert.Empty(result.Value.ByType);
        Assert.Empty(result.Value.WithRedFlag);
        Assert.Empty(result.Value.WithOperatingCountry);
    }
}
