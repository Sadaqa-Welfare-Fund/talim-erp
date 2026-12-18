using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Interactions.Queries.GetInteractionFeed;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Common;
using Talim.Erp.Srm.Domain.Contacts.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The merge, and the two properties it is easy to break without noticing: every log has to contribute its top
/// <c>pageNumber × pageSize</c> rows (not its own page N), and a log the filter excludes must not be read at all.
/// <para>
/// The two name resolvers are the real ones over mocked repositories rather than mocks of themselves. Batching
/// is a claim about how many lookups happen, and a mocked resolver cannot be wrong about it.
/// </para>
/// </summary>
public class GetInteractionFeedQueryHandlerTests
{
    private static readonly DateTimeOffset Base = new(2026, 8, 10, 12, 0, 0, TimeSpan.Zero);

    private readonly Mock<IPartnerActivityLogRepository> _partnerLogs = new();
    private readonly Mock<IContactActivityLogRepository> _contactLogs = new();
    private readonly Mock<ICampaignActivityLogRepository> _campaignLogs = new();
    private readonly Mock<IProjectActivityLogRepository> _projectLogs = new();
    private readonly Mock<ITaskActivityLogRepository> _taskLogs = new();

    private readonly Mock<IPartnerRepository> _partners = new();
    private readonly Mock<IContactRepository> _contacts = new();
    private readonly Mock<ICampaignRepository> _campaigns = new();
    private readonly Mock<IProjectRepository> _projects = new();
    private readonly Mock<ITaskRepository> _tasks = new();

    private readonly Mock<IUserDisplayNameDirectory> _users = new();

    public GetInteractionFeedQueryHandlerTests()
    {
        SetupPartnerLogs();
        SetupContactLogs();
        SetupCampaignLogs();
        SetupProjectLogs();
        SetupTaskLogs();

        _partners.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _contacts.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _campaigns.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _projects.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _tasks.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        _users.Setup(d => d.GetDisplayNamesAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, string>());
    }

    private void SetupPartnerLogs(params PartnerActivityLog[] rows) =>
        _partnerLogs
            .Setup(r => r.ListRecentAsync(
                It.IsAny<ActivityFeedFilter>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(rows);

    private void SetupContactLogs(params ContactActivityLog[] rows) =>
        _contactLogs
            .Setup(r => r.ListRecentAsync(
                It.IsAny<ActivityFeedFilter>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(rows);

    private void SetupCampaignLogs(params CampaignActivityLog[] rows) =>
        _campaignLogs
            .Setup(r => r.ListRecentAsync(
                It.IsAny<ActivityFeedFilter>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(rows);

    private void SetupProjectLogs(params ProjectActivityLog[] rows) =>
        _projectLogs
            .Setup(r => r.ListRecentAsync(
                It.IsAny<ActivityFeedFilter>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(rows);

    private void SetupTaskLogs(params TaskActivityLog[] rows) =>
        _taskLogs
            .Setup(r => r.ListRecentAsync(
                It.IsAny<ActivityFeedFilter>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(rows);

    private void SetupCounts(int partner = 0, int contact = 0, int campaign = 0, int project = 0, int task = 0)
    {
        _partnerLogs.Setup(r => r.CountRecentAsync(It.IsAny<ActivityFeedFilter>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(partner);
        _contactLogs.Setup(r => r.CountRecentAsync(It.IsAny<ActivityFeedFilter>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(contact);
        _campaignLogs.Setup(r => r.CountRecentAsync(It.IsAny<ActivityFeedFilter>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(campaign);
        _projectLogs.Setup(r => r.CountRecentAsync(It.IsAny<ActivityFeedFilter>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(project);
        _taskLogs.Setup(r => r.CountRecentAsync(It.IsAny<ActivityFeedFilter>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(task);
    }

    private GetInteractionFeedQueryHandler Handler() => new(
        _partnerLogs.Object, _contactLogs.Object, _campaignLogs.Object, _projectLogs.Object, _taskLogs.Object,
        new ActivityActorNameResolver(_users.Object, NullLogger<ActivityActorNameResolver>.Instance),
        new InteractionEntityNameResolver(
            _partners.Object, _contacts.Object, _campaigns.Object, _projects.Object, _tasks.Object));

    // ── The merge ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Items_from_several_logs_come_back_newest_first()
    {
        SetupPartnerLogs(PartnerActivityLog.Create(Guid.NewGuid(), "ProfileUpdated", "p", Base));
        SetupTaskLogs(TaskActivityLog.Create(Guid.NewGuid(), "Completed", "t", Base.AddMinutes(2)));
        SetupCampaignLogs(CampaignActivityLog.Create(Guid.NewGuid(), "Activated", "c", Base.AddMinutes(1)));

        var result = await Handler().Handle(new GetInteractionFeedQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(["Completed", "Activated", "ProfileUpdated"], result.Value.Items.Select(i => i.Action));
        Assert.Equal(["Tasks", "Campaigns", "Partners"], result.Value.Items.Select(i => i.EntityType));
    }

    /// <summary>
    /// The property the whole merge turns on. Every log must offer its top <c>pageNumber × pageSize</c> rows,
    /// because a global page can be filled entirely from one of them. Asking each log for its own page N returns
    /// rows the global page N is not made of, and the result looks right while silently omitting rows.
    /// </summary>
    [Fact]
    public async Task Every_log_is_asked_for_the_top_page_times_size_rows()
    {
        await Handler().Handle(new GetInteractionFeedQuery(PageNumber: 3, PageSize: 20), CancellationToken.None);

        _partnerLogs.Verify(r => r.ListRecentAsync(It.IsAny<ActivityFeedFilter>(), 60, It.IsAny<CancellationToken>()));
        _contactLogs.Verify(r => r.ListRecentAsync(It.IsAny<ActivityFeedFilter>(), 60, It.IsAny<CancellationToken>()));
        _campaignLogs.Verify(r => r.ListRecentAsync(It.IsAny<ActivityFeedFilter>(), 60, It.IsAny<CancellationToken>()));
        _projectLogs.Verify(r => r.ListRecentAsync(It.IsAny<ActivityFeedFilter>(), 60, It.IsAny<CancellationToken>()));
        _taskLogs.Verify(r => r.ListRecentAsync(It.IsAny<ActivityFeedFilter>(), 60, It.IsAny<CancellationToken>()));
    }

    /// <summary>A page whose rows all come from one log is the case a per-log paging bug returns empty for.</summary>
    [Fact]
    public async Task A_page_filled_entirely_from_one_log_is_returned()
    {
        var partnerId = Guid.NewGuid();
        SetupPartnerLogs([.. Enumerable.Range(0, 10)
            .Select(i => PartnerActivityLog.Create(partnerId, "Created", $"row {i}", Base.AddMinutes(i)))]);
        SetupTaskLogs(TaskActivityLog.Create(Guid.NewGuid(), "Completed", "old task", Base.AddDays(-1)));

        var result = await Handler().Handle(
            new GetInteractionFeedQuery(PageNumber: 2, PageSize: 3), CancellationToken.None);

        // Global rows 4-6, all from the partner log: minutes 6, 5, 4.
        Assert.Equal(["row 6", "row 5", "row 4"], result.Value.Items.Select(i => i.Description));
    }

    /// <summary>Rows sharing a timestamp must not drift between pages: page one and page two together must
    /// contain every row exactly once.</summary>
    [Fact]
    public async Task Rows_sharing_a_timestamp_never_appear_twice_or_go_missing()
    {
        SetupPartnerLogs([.. Enumerable.Range(0, 6)
            .Select(_ => PartnerActivityLog.Create(Guid.NewGuid(), "Created", "p", Base))]);
        SetupTaskLogs([.. Enumerable.Range(0, 6)
            .Select(_ => TaskActivityLog.Create(Guid.NewGuid(), "Created", "t", Base))]);

        var first = await Handler().Handle(
            new GetInteractionFeedQuery(PageNumber: 1, PageSize: 6), CancellationToken.None);
        var second = await Handler().Handle(
            new GetInteractionFeedQuery(PageNumber: 2, PageSize: 6), CancellationToken.None);

        var ids = first.Value.Items.Select(i => i.Id).Concat(second.Value.Items.Select(i => i.Id)).ToList();

        Assert.Equal(12, ids.Count);
        Assert.Equal(12, ids.Distinct().Count());
    }

    [Fact]
    public async Task The_total_is_the_sum_of_the_per_log_counts()
    {
        SetupCounts(partner: 10, contact: 5, campaign: 3, project: 2, task: 1);

        var result = await Handler().Handle(new GetInteractionFeedQuery(), CancellationToken.None);

        Assert.Equal(21, result.Value.TotalCount);
    }

    [Fact]
    public async Task An_empty_feed_returns_an_empty_page_with_a_zero_total()
    {
        var result = await Handler().Handle(new GetInteractionFeedQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Items);
        Assert.Equal(0, result.Value.TotalCount);
    }

    // ── Filters ──────────────────────────────────────────────────────────────

    /// <summary>A type left out is a log never touched — not a log read and discarded. That is what makes the
    /// entity-type filter cheaper than filtering the merged result.</summary>
    [Fact]
    public async Task An_excluded_entity_type_is_not_read_at_all()
    {
        await Handler().Handle(
            new GetInteractionFeedQuery(EntityTypes: [SrmModule.Partners]), CancellationToken.None);

        _partnerLogs.Verify(
            r => r.ListRecentAsync(It.IsAny<ActivityFeedFilter>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
            Times.Once);

        _contactLogs.VerifyNoOtherCalls();
        _campaignLogs.VerifyNoOtherCalls();
        _projectLogs.VerifyNoOtherCalls();
        _taskLogs.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task The_filters_reach_every_log_unchanged()
    {
        var actor = Guid.NewGuid();
        var from = Base.AddDays(-7);
        var to = Base;

        await Handler().Handle(
            new GetInteractionFeedQuery(From: from, To: to, ActorUserId: actor, Action: "ProfileUpdated"),
            CancellationToken.None);

        // Written out rather than through a helper: an expression tree cannot call a local function, and Moq
        // matchers are expression trees.
        var expected = new ActivityFeedFilter(from, to, actor, "ProfileUpdated");

        _partnerLogs.Verify(r => r.ListRecentAsync(
            expected, It.IsAny<int>(), It.IsAny<CancellationToken>()));
        _taskLogs.Verify(r => r.ListRecentAsync(
            expected, It.IsAny<int>(), It.IsAny<CancellationToken>()));

        // The count must see the same filter, or the total would describe a different feed than the page.
        _partnerLogs.Verify(r => r.CountRecentAsync(expected, It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task An_empty_entity_type_list_means_every_type()
    {
        await Handler().Handle(new GetInteractionFeedQuery(EntityTypes: []), CancellationToken.None);

        _partnerLogs.Verify(r => r.ListRecentAsync(
            It.IsAny<ActivityFeedFilter>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Once);
        _taskLogs.Verify(r => r.ListRecentAsync(
            It.IsAny<ActivityFeedFilter>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>Notes and Documents are members of the vocabulary and keep no log yet. Naming them is legal and
    /// contributes nothing, so the feed does not have to grow a second list of "types that actually have a
    /// log".</summary>
    [Fact]
    public async Task A_type_with_no_log_contributes_nothing_and_is_not_an_error()
    {
        var result = await Handler().Handle(
            new GetInteractionFeedQuery(EntityTypes: [SrmModule.Notes, SrmModule.Documents]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Items);
        _partnerLogs.VerifyNoOtherCalls();
    }

    // ── Names ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task An_item_carries_its_entity_name()
    {
        var partner = PartnerTestData.ValidPartner("Acme Relief", Base);
        SetupPartnerLogs(PartnerActivityLog.Create(partner.Id, "ProfileUpdated", "p", Base));
        _partners.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([partner]);

        var result = await Handler().Handle(new GetInteractionFeedQuery(), CancellationToken.None);

        var item = Assert.Single(result.Value.Items);
        Assert.Equal("Acme Relief", item.EntityName);
        Assert.Equal(partner.Id, item.EntityId);
        Assert.Equal("Partners", item.EntityType);
    }

    /// <summary>One lookup per type present on the page, and none for a type the page did not return.</summary>
    [Fact]
    public async Task Names_are_looked_up_once_per_type_present_and_never_for_an_absent_one()
    {
        var partnerId = Guid.NewGuid();
        SetupPartnerLogs([.. Enumerable.Range(0, 5)
            .Select(i => PartnerActivityLog.Create(partnerId, "Created", $"row {i}", Base.AddMinutes(i)))]);

        await Handler().Handle(new GetInteractionFeedQuery(), CancellationToken.None);

        // Five rows about one partner: one lookup, not five.
        _partners.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Once);

        // No task rows on the page, so the task repository is never asked.
        _tasks.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>Losing the record of an act because its subject cannot be named would be an audit trail lying by
    /// omission. The item keeps everything except the name.</summary>
    [Fact]
    public async Task An_unresolvable_entity_keeps_its_place_in_the_feed()
    {
        var missing = Guid.NewGuid();
        SetupPartnerLogs(PartnerActivityLog.Create(missing, "ProfileUpdated", "still recorded", Base));

        var result = await Handler().Handle(new GetInteractionFeedQuery(), CancellationToken.None);

        var item = Assert.Single(result.Value.Items);
        Assert.Null(item.EntityName);
        Assert.Equal(missing, item.EntityId);
        Assert.Equal("Partners", item.EntityType);
        Assert.Equal("still recorded", item.Description);
    }

    /// <summary>The name is resolved on read, so it is whatever the record says now — deliberately, unlike the
    /// description, which is the text stored at the time.</summary>
    [Fact]
    public async Task The_entity_name_is_the_current_one()
    {
        var contact = ContactAggregate.Create(
            "Renamed Since", Base,
            EmailAddress.Create("renamed@acme.org"), PhoneNumber.Create("+61400000002"));
        SetupContactLogs(ContactActivityLog.Create(contact.Id, "Updated", "Contact updated (Name).", Base));
        _contacts.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([contact]);

        var result = await Handler().Handle(new GetInteractionFeedQuery(), CancellationToken.None);

        var item = Assert.Single(result.Value.Items);
        Assert.Equal("Renamed Since", item.EntityName);
        Assert.Equal("Contact updated (Name).", item.Description);
    }

    /// <summary>A row written outside an HTTP request carries no stamp. It is still an act that happened.</summary>
    [Fact]
    public async Task A_row_with_no_audit_stamp_is_returned_with_no_actor()
    {
        SetupPartnerLogs(PartnerActivityLog.Create(Guid.NewGuid(), "Created", "p", Base));

        var result = await Handler().Handle(new GetInteractionFeedQuery(), CancellationToken.None);

        Assert.Null(Assert.Single(result.Value.Items).Actor);
    }
}
