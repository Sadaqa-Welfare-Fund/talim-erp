using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Projects.Queries.GetProjectStatistics;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.ProjectTypes.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Enums;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// What the handler adds on top of the repository's raw counts: the closed axes' missing members, the open axes'
/// order and names, and the instant the delay count is taken at.
/// </summary>
public class ProjectStatisticsHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid Relief = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Wash = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Kenya = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private readonly Mock<IProjectRepository> _repository = new();
    private readonly Mock<IProjectTypeRepository> _projectTypes = new();
    private readonly Mock<ICountryRepository> _countries = new();

    private GetProjectStatisticsQueryHandler Handler(ProjectStatisticCounts counts)
    {
        _repository
            .Setup(r => r.GetStatisticsAsync(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(counts);

        _projectTypes
            .Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([Named(ProjectType.Create("Relief"), Relief), Named(ProjectType.Create("WASH"), Wash)]);
        _countries
            .Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([Named(Country.Create("Kenya", "KEN"), Kenya)]);

        return new GetProjectStatisticsQueryHandler(
            _repository.Object, _projectTypes.Object, _countries.Object, new FakeTimeProvider(Now));
    }

    /// <summary>Catalogue ids are database-assigned, so a fake needs the id forced to a known value.</summary>
    private static T Named<T>(T row, Guid id)
    {
        typeof(T).GetProperty("Id")!.SetValue(row, id);
        return row;
    }

    private static ProjectStatisticCounts Counts(
        int total = 0,
        int paused = 0,
        int delayed = 0,
        long beneficiaries = 0,
        long targetQuantity = 0,
        IReadOnlyDictionary<ProjectStatus, int>? byStatus = null,
        IReadOnlyDictionary<ProjectPriority, int>? byPriority = null,
        IReadOnlyDictionary<Guid, int>? byType = null,
        IReadOnlyDictionary<Guid, int>? byCountry = null) =>
        new(total, paused, delayed, beneficiaries, targetQuantity,
            byStatus ?? new Dictionary<ProjectStatus, int>(),
            byPriority ?? new Dictionary<ProjectPriority, int>(),
            byType ?? new Dictionary<Guid, int>(),
            byCountry ?? new Dictionary<Guid, int>());

    [Fact]
    public async Task Closed_axes_carry_every_member_in_member_order()
    {
        var handler = Handler(Counts(
            total: 5,
            byStatus: new Dictionary<ProjectStatus, int> { [ProjectStatus.InProgress] = 5 },
            byPriority: new Dictionary<ProjectPriority, int> { [ProjectPriority.High] = 5 }));

        var result = await handler.Handle(new GetProjectStatisticsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            ["Draft", "Proposal", "Planned", "InProgress", "Completed", "Rejected", "Cancelled"],
            result.Value.ByStatus.Select(b => b.Id));
        Assert.Equal(["Low", "Medium", "High", "Urgent"], result.Value.ByPriority.Select(b => b.Id));
        Assert.Equal([0, 0, 0, 5, 0, 0, 0], result.Value.ByStatus.Select(b => b.Count));
    }

    [Fact]
    public async Task Open_axes_are_named_and_ordered_by_count()
    {
        var handler = Handler(Counts(
            total: 9,
            byType: new Dictionary<Guid, int> { [Relief] = 3, [Wash] = 6 },
            byCountry: new Dictionary<Guid, int> { [Kenya] = 9 }));

        var result = await handler.Handle(new GetProjectStatisticsQuery(), CancellationToken.None);

        Assert.Equal(["WASH", "Relief"], result.Value.ByType.Select(b => b.Name));
        Assert.Equal([6, 3], result.Value.ByType.Select(b => b.Count));
        Assert.Equal("Kenya", Assert.Single(result.Value.ByCountry).Name);
    }

    [Fact]
    public async Task The_instant_reaches_the_repository()
    {
        DateTimeOffset? captured = null;
        _repository
            .Setup(r => r.GetStatisticsAsync(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .Callback<DateTimeOffset, CancellationToken>((instant, _) => captured = instant)
            .ReturnsAsync(Counts());
        _projectTypes
            .Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _countries
            .Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var handler = new GetProjectStatisticsQueryHandler(
            _repository.Object, _projectTypes.Object, _countries.Object, new FakeTimeProvider(Now));

        await handler.Handle(new GetProjectStatisticsQuery(), CancellationToken.None);

        // The clock is the handler's, read once and passed down — not the repository's, and not the caller's.
        Assert.Equal(Now, captured);
    }

    [Fact]
    public async Task The_instant_is_echoed_as_generatedAt()
    {
        var handler = Handler(Counts(total: 5, delayed: 2));

        var result = await handler.Handle(new GetProjectStatisticsQuery(), CancellationToken.None);

        // `delayed` is only reproducible if the caller can see which instant produced it.
        Assert.Equal(Now, result.Value.GeneratedAt);
    }

    [Fact]
    public async Task A_supplied_instant_wins_over_the_module_clock()
    {
        // How the overview keeps its two clock-dependent members in agreement: it reads the clock once and hands
        // the same moment to both. The module's own endpoint never supplies one.
        var composed = new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero);
        DateTimeOffset? captured = null;
        _repository
            .Setup(r => r.GetStatisticsAsync(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .Callback<DateTimeOffset, CancellationToken>((instant, _) => captured = instant)
            .ReturnsAsync(Counts());
        _projectTypes
            .Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _countries
            .Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var handler = new GetProjectStatisticsQueryHandler(
            _repository.Object, _projectTypes.Object, _countries.Object, new FakeTimeProvider(Now));

        var result = await handler.Handle(new GetProjectStatisticsQuery(composed), CancellationToken.None);

        Assert.Equal(composed, captured);
        Assert.Equal(composed, result.Value.GeneratedAt);
    }

    [Fact]
    public async Task Scalars_and_sums_pass_through_untouched()
    {
        var handler = Handler(Counts(
            total: 120, paused: 8, delayed: 11, beneficiaries: 45000, targetQuantity: 8200));

        var result = await handler.Handle(new GetProjectStatisticsQuery(), CancellationToken.None);

        Assert.Equal(120, result.Value.Total);
        Assert.Equal(8, result.Value.Paused);
        Assert.Equal(11, result.Value.Delayed);
        Assert.Equal(45000, result.Value.Beneficiaries);
        Assert.Equal(8200, result.Value.TargetQuantity);
    }

    [Fact]
    public async Task An_empty_module_still_returns_every_closed_member()
    {
        var handler = Handler(Counts());

        var result = await handler.Handle(new GetProjectStatisticsQuery(), CancellationToken.None);

        Assert.Equal(0, result.Value.Total);
        Assert.Equal(7, result.Value.ByStatus.Count);
        Assert.Equal(4, result.Value.ByPriority.Count);
        Assert.Empty(result.Value.ByType);
        Assert.Empty(result.Value.ByCountry);
    }

    /// <summary>A clock pinned to one instant. Declared here rather than shared because the task handler tests
    /// keep their own for the same reason — a two-line stub is cheaper to read in place than to import.</summary>
    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
