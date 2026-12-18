using Ardalis.SmartEnum;
using Moq;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Interactions.Queries.GetInteractionActions;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The action vocabulary: five logs folded into one list, each code naming the types that record it.
/// <para>
/// The property worth protecting is the grouping. A flat list of codes would let a client offer an action only
/// tasks record to somebody filtering partners — a filter guaranteed to return nothing, which reads as "there is
/// no blocked partner activity" rather than "partners cannot be blocked".
/// </para>
/// </summary>
public class GetInteractionActionsQueryHandlerTests
{
    private readonly Mock<IPartnerActivityLogRepository> _partnerLogs = new();
    private readonly Mock<IContactActivityLogRepository> _contactLogs = new();
    private readonly Mock<ICampaignActivityLogRepository> _campaignLogs = new();
    private readonly Mock<IProjectActivityLogRepository> _projectLogs = new();
    private readonly Mock<ITaskActivityLogRepository> _taskLogs = new();

    public GetInteractionActionsQueryHandlerTests()
    {
        Partner();
        Contact();
        Campaign();
        Project();
        Task();
    }

    private void Partner(params string[] actions) =>
        _partnerLogs.Setup(r => r.ListDistinctActionsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(actions);

    private void Contact(params string[] actions) =>
        _contactLogs.Setup(r => r.ListDistinctActionsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(actions);

    private void Campaign(params string[] actions) =>
        _campaignLogs.Setup(r => r.ListDistinctActionsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(actions);

    private void Project(params string[] actions) =>
        _projectLogs.Setup(r => r.ListDistinctActionsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(actions);

    private void Task(params string[] actions) =>
        _taskLogs.Setup(r => r.ListDistinctActionsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(actions);

    private GetInteractionActionsQueryHandler Handler() => new(
        _partnerLogs.Object, _contactLogs.Object, _campaignLogs.Object, _projectLogs.Object, _taskLogs.Object);

    private async Task<IReadOnlyList<Application.DTOs.InteractionActionDto>> ActionsAsync()
    {
        var result = await Handler().Handle(new GetInteractionActionsQuery(), CancellationToken.None);
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    [Fact]
    public async Task A_code_recorded_by_several_logs_comes_back_once()
    {
        Partner("Created");
        Contact("Created");
        Campaign("Created");

        var actions = await ActionsAsync();

        Assert.Equal("Created", Assert.Single(actions).Action);
    }

    [Fact]
    public async Task A_code_recorded_by_one_log_names_only_that_type()
    {
        Task("Blocked");

        var action = Assert.Single(await ActionsAsync());

        Assert.Equal("Blocked", action.Action);
        Assert.Equal(["Tasks"], action.EntityTypes);
    }

    [Fact]
    public async Task A_code_recorded_by_two_logs_names_both()
    {
        Partner("Approved");
        Project("Approved");

        var action = Assert.Single(await ActionsAsync());

        Assert.Equal(["Partners", "Projects"], action.EntityTypes);
    }

    /// <summary>Without a declared order, `DISTINCT` returns whatever the scan produced — which can differ
    /// between requests over the same rows and would reshuffle a control built from it.</summary>
    [Fact]
    public async Task The_codes_come_back_sorted_and_repeat_the_same_order()
    {
        Partner("ProfileUpdated", "Approved", "Created");
        Task("Blocked");

        var first = await ActionsAsync();
        var second = await ActionsAsync();

        Assert.Equal(["Approved", "Blocked", "Created", "ProfileUpdated"], first.Select(a => a.Action));
        Assert.Equal(first.Select(a => a.Action), second.Select(a => a.Action));
    }

    /// <summary>The types under a code follow the module order `SrmModule` declares, not the order the logs
    /// happened to be queried in.</summary>
    [Fact]
    public async Task The_types_under_a_code_are_ordered_by_module()
    {
        Task("Created");
        Campaign("Created");
        Partner("Created");

        Assert.Equal(["Campaigns", "Partners", "Tasks"], Assert.Single(await ActionsAsync()).EntityTypes);
    }

    [Fact]
    public async Task No_activity_at_all_returns_an_empty_list()
    {
        var result = await Handler().Handle(new GetInteractionActionsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    /// <summary>An empty log contributes nothing and is not an error — the ordinary state of a fresh
    /// environment, and of Notes and Documents until their logs exist.</summary>
    [Fact]
    public async Task An_empty_log_beside_a_populated_one_contributes_nothing()
    {
        Partner("Created");

        var action = Assert.Single(await ActionsAsync());

        Assert.Equal(["Partners"], action.EntityTypes);
    }

    /// <summary>The names have to be values the feed's own filter accepts, or a client narrowing one by the
    /// other would compare two vocabularies.</summary>
    [Fact]
    public async Task Every_type_named_is_a_value_the_feed_filter_accepts()
    {
        Partner("Created");
        Contact("Created");
        Campaign("Created");
        Project("Created");
        Task("Created");

        var names = SmartEnum<SrmModule>.List.Select(m => m.Name).ToHashSet(StringComparer.Ordinal);

        Assert.All(
            (await ActionsAsync()).SelectMany(a => a.EntityTypes),
            type => Assert.Contains(type, names));
    }
}
