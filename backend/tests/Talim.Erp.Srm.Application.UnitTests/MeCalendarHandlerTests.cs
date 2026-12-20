using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Me.Queries.GetMeCalendar;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The calendar handler's own decisions: who the rows are for, which modules are asked, and the merge order. The
/// repositories are stubbed — their filters are the persistence tests' business.
/// </summary>
public class MeCalendarHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Me = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    // A month in UTC+3, as a client would send it before normalizing: the response echoes it in UTC.
    private static readonly DateTimeOffset From = new(2026, 12, 1, 0, 0, 0, TimeSpan.FromHours(3));
    private static readonly DateTimeOffset To = new(2027, 1, 1, 0, 0, 0, TimeSpan.FromHours(3));

    private static readonly SrmModule[] AllThree = [SrmModule.Tasks, SrmModule.Projects, SrmModule.Campaigns];

    private readonly Mock<ITaskRepository> _tasks = new();
    private readonly Mock<IProjectRepository> _projects = new();
    private readonly Mock<ICampaignRepository> _campaigns = new();

    private void Rows(
        IReadOnlyList<MeCalendarRow>? tasks = null,
        IReadOnlyList<MeCalendarRow>? projects = null,
        IReadOnlyList<MeCalendarRow>? campaigns = null)
    {
        _tasks.Setup(r => r.GetMineCalendarAsync(
                It.IsAny<Guid>(), It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(tasks ?? []);
        _projects.Setup(r => r.GetMineCalendarAsync(
                It.IsAny<Guid>(), It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(projects ?? []);
        _campaigns.Setup(r => r.GetMineCalendarAsync(
                It.IsAny<Guid>(), It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(campaigns ?? []);
    }

    private GetMeCalendarQueryHandler Handler(Guid? userId)
    {
        var user = new Mock<ICurrentUserContext>();
        user.SetupGet(u => u.LocalUserId).Returns(userId);
        return new GetMeCalendarQueryHandler(
            _tasks.Object, _projects.Object, _campaigns.Object, new FakeTimeProvider(Now), user.Object);
    }

    private static MeCalendarRow Row(string kind, Guid id, DateTimeOffset date) =>
        kind == MeCalendarItemKind.Task
            ? new MeCalendarRow(kind, id, "t", date, MeCalendarDateKind.Due, "Pending", false, "High", false, null)
            : new MeCalendarRow(kind, id, "p", date, MeCalendarDateKind.End, "Active", false, null, null,
                kind == MeCalendarItemKind.Project ? false : null);

    [Fact]
    public async Task An_unprovisioned_caller_gets_empty_items_and_no_repository_is_asked()
    {
        Rows();

        var result = await Handler(null).Handle(new GetMeCalendarQuery(From, To, AllThree), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Items);
        _tasks.VerifyNoOtherCalls();
        _projects.VerifyNoOtherCalls();
        _campaigns.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task The_window_is_echoed_in_utc()
    {
        Rows();

        var result = await Handler(Me).Handle(new GetMeCalendarQuery(From, To, AllThree), CancellationToken.None);

        Assert.Equal(TimeSpan.Zero, result.Value.From.Offset);
        Assert.Equal(TimeSpan.Zero, result.Value.To.Offset);
        Assert.Equal(new DateTimeOffset(2026, 11, 30, 21, 0, 0, TimeSpan.Zero), result.Value.From);
        Assert.Equal(new DateTimeOffset(2026, 12, 31, 21, 0, 0, TimeSpan.Zero), result.Value.To);
    }

    [Fact]
    public async Task Every_repository_is_asked_for_the_caller_the_window_and_one_instant()
    {
        Rows();

        await Handler(Me).Handle(new GetMeCalendarQuery(From, To, AllThree), CancellationToken.None);

        _tasks.Verify(r => r.GetMineCalendarAsync(Me, From, To, Now, It.IsAny<CancellationToken>()), Times.Once);
        _projects.Verify(r => r.GetMineCalendarAsync(Me, From, To, Now, It.IsAny<CancellationToken>()), Times.Once);
        _campaigns.Verify(r => r.GetMineCalendarAsync(Me, From, To, Now, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Only_the_readable_modules_repositories_are_called()
    {
        var taskId = Guid.NewGuid();
        var campaignId = Guid.NewGuid();
        Rows(
            tasks: [Row(MeCalendarItemKind.Task, taskId, Now)],
            projects: [Row(MeCalendarItemKind.Project, Guid.NewGuid(), Now)],
            campaigns: [Row(MeCalendarItemKind.Campaign, campaignId, Now)]);

        // Partners is readable too, but has nothing to pin: it is ignored, not an error.
        var result = await Handler(Me).Handle(
            new GetMeCalendarQuery(From, To, [SrmModule.Tasks, SrmModule.Campaigns, SrmModule.Partners]),
            CancellationToken.None);

        Assert.Equal(
            [MeCalendarItemKind.Campaign, MeCalendarItemKind.Task],
            result.Value.Items.Select(i => i.Kind).ToArray());
        Assert.Equal([campaignId, taskId], result.Value.Items.Select(i => i.Id).ToArray());
        _projects.Verify(r => r.GetMineCalendarAsync(
                It.IsAny<Guid>(), It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task No_readable_module_asks_nothing_and_returns_empty_items()
    {
        Rows();

        var result = await Handler(Me).Handle(new GetMeCalendarQuery(From, To, []), CancellationToken.None);

        Assert.Empty(result.Value.Items);
        _tasks.VerifyNoOtherCalls();
        _projects.VerifyNoOtherCalls();
        _campaigns.VerifyNoOtherCalls();
    }

    /// <summary>Date first; on the same instant, kind (ordinal on the wire value: campaign, project, task); on the
    /// same kind, id. Deterministic, so a day panel never reshuffles between loads.</summary>
    [Fact]
    public async Task The_merge_is_ordered_by_date_then_kind_then_id()
    {
        var early = Now.AddDays(1);
        var late = Now.AddDays(2);
        var idLow = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var idHigh = Guid.Parse("00000000-0000-0000-0000-000000000002");

        Rows(
            tasks: [Row(MeCalendarItemKind.Task, idHigh, early), Row(MeCalendarItemKind.Task, idLow, early),
                Row(MeCalendarItemKind.Task, idLow, late)],
            projects: [Row(MeCalendarItemKind.Project, idHigh, early)],
            campaigns: [Row(MeCalendarItemKind.Campaign, idHigh, late), Row(MeCalendarItemKind.Campaign, idLow, early)]);

        var result = await Handler(Me).Handle(new GetMeCalendarQuery(From, To, AllThree), CancellationToken.None);

        Assert.Equal(
            [
                (early, MeCalendarItemKind.Campaign, idLow),
                (early, MeCalendarItemKind.Project, idHigh),
                (early, MeCalendarItemKind.Task, idLow),
                (early, MeCalendarItemKind.Task, idHigh),
                (late, MeCalendarItemKind.Campaign, idHigh),
                (late, MeCalendarItemKind.Task, idLow),
            ],
            result.Value.Items.Select(i => (i.Date, i.Kind, i.Id)).ToArray());
    }

    [Fact]
    public async Task A_row_is_carried_through_field_for_field()
    {
        var id = Guid.NewGuid();
        Rows(tasks: [new MeCalendarRow(
            MeCalendarItemKind.Task, id, "Call partner", Now, MeCalendarDateKind.Due, "InProgress", true, "High", true,
            null)]);

        var result = await Handler(Me).Handle(new GetMeCalendarQuery(From, To, AllThree), CancellationToken.None);

        var item = Assert.Single(result.Value.Items);
        Assert.Equal(MeCalendarItemKind.Task, item.Kind);
        Assert.Equal(id, item.Id);
        Assert.Equal("Call partner", item.Title);
        Assert.Equal(Now, item.Date);
        Assert.Equal(MeCalendarDateKind.Due, item.DateKind);
        Assert.Equal("InProgress", item.Status);
        Assert.True(item.IsOverdue);
        Assert.Equal("High", item.Priority);
        Assert.True(item.IsBlocked);
        Assert.Null(item.IsPaused);
    }

    /// <summary>A clock pinned to one instant, as the other Me handler tests keep their own.</summary>
    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
