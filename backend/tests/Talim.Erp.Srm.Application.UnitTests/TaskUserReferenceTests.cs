using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Tasks.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// Naming the users a task references is only affordable at one lookup for the whole page. A projection test
/// cannot see the difference — it is handed a names bag either way — so these count the reads, and then check
/// what the mapper does with what comes back.
/// </summary>
public sealed class TaskUserReferenceTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Due = Now.AddDays(5);

    private readonly Mock<IUserDisplayNameDirectory> _users = new();
    private readonly Guid _taskTypeId = Guid.NewGuid();

    private static TaskItem Task(Guid assigneeUserId) =>
        TaskItem.Create("Call", Due, Now, Guid.NewGuid(), assigneeUserId, TaskItemPriority.Medium,
            partnerId: Guid.NewGuid());

    private void Resolves(params (Guid Id, string Name)[] users) =>
        _users.Setup(u => u.GetDisplayNamesAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(users.ToDictionary(u => u.Id, u => u.Name) as IReadOnlyDictionary<Guid, string>);

    private TaskCatalogueNameResolver Resolver()
    {
        var taskTypes = new Mock<ITaskTypeRepository>();
        taskTypes.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([TaskType.Create("Call")]);
        var tags = new Mock<ITagRepository>();
        tags.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Tag>());

        // Every task names an owner, so the owner lookup for that kind actually runs. Stubbed to return
        // nothing: these cases are about the *user* names, and an owner the resolver cannot name falls back to
        // its id, which is not what is under test here. An unstubbed mock would hand back null and the
        // resolver would throw on projecting it — a crash that says nothing about the code under test.
        var partners = new Mock<IPartnerRepository>();
        partners.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<PartnerAggregate>());

        return new TaskCatalogueNameResolver(
            taskTypes.Object, tags.Object, _users.Object,
            partners.Object, new Mock<ICampaignRepository>().Object,
            new Mock<IProjectRepository>().Object, new Mock<IContactRepository>().Object);
    }

    // ── The dispatch ──────────────────────────────────────────────────────────

    /// <summary>**The one that matters.** A page of tasks assigned to different people must resolve them in one
    /// call. Reaching for the single-id lookup instead would pass every other test in this file.</summary>
    [Fact]
    public async Task A_page_resolves_every_assignee_in_one_lookup()
    {
        var ana = Guid.NewGuid();
        var bilal = Guid.NewGuid();
        Resolves((ana, "Ana Souza"), (bilal, "Bilal Khan"));

        await Resolver().ResolveForListAsync(
            [Task(ana), Task(bilal), Task(ana)], CancellationToken.None);

        _users.Verify(
            u => u.GetDisplayNamesAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task The_lookup_is_asked_for_distinct_ids_only()
    {
        var ana = Guid.NewGuid();
        List<Guid>? asked = null;
        _users.Setup(u => u.GetDisplayNamesAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .Callback((IEnumerable<Guid> ids, CancellationToken _) => asked = ids.ToList())
            .ReturnsAsync(new Dictionary<Guid, string>());

        await Resolver().ResolveForListAsync([Task(ana), Task(ana)], CancellationToken.None);

        Assert.Equal([ana], asked);
    }

    /// <summary>An empty page never reaches the seam at all — the resolver short-circuits before any lookup.</summary>
    [Fact]
    public async Task An_empty_page_queries_nothing()
    {
        await Resolver().ResolveForListAsync([], CancellationToken.None);

        _users.Verify(
            u => u.GetDisplayNamesAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    // ── What the mapper does with it ──────────────────────────────────────────

    [Fact]
    public async Task The_assignee_comes_back_named()
    {
        var ana = Guid.NewGuid();
        Resolves((ana, "Ana Souza"));
        var task = Task(ana);

        var names = await Resolver().ResolveAsync(task, CancellationToken.None);
        var dto = TaskMappers.ToDto(task, names, Now);

        Assert.Equal(ana, dto.Assignee.Id);
        Assert.Equal("Ana Souza", dto.Assignee.Name);
    }

    /// <summary>A missing row should be impossible — but if it happens, the read degrades to showing the id
    /// rather than failing. Visibly wrong beats a 500.</summary>
    [Fact]
    public async Task An_unresolvable_assignee_falls_back_to_its_id()
    {
        var ghost = Guid.NewGuid();
        Resolves();
        var task = Task(ghost);

        var names = await Resolver().ResolveAsync(task, CancellationToken.None);
        var dto = TaskMappers.ToDto(task, names, Now);

        Assert.Equal(ghost, dto.Assignee.Id);
        Assert.Equal(ghost.ToString(), dto.Assignee.Name);
    }

    [Fact]
    public async Task Transition_actors_are_named_when_present_and_absent_otherwise()
    {
        var ana = Guid.NewGuid();
        var bilal = Guid.NewGuid();
        Resolves((ana, "Ana Souza"), (bilal, "Bilal Khan"));

        var untouched = Task(ana);
        var blocked = Task(ana);
        blocked.Block("waiting", bilal, Now);

        var resolver = Resolver();
        var plain = TaskMappers.ToDto(untouched, await resolver.ResolveAsync(untouched, CancellationToken.None), Now);
        var stuck = TaskMappers.ToDto(blocked, await resolver.ResolveAsync(blocked, CancellationToken.None), Now);

        Assert.Null(plain.BlockedBy);
        Assert.Null(plain.CancelledBy);
        Assert.Equal("Bilal Khan", stuck.BlockedBy!.Name);
    }

    /// <summary>The list row carries the same named assignee the detail read does — a client renders a table
    /// without a second call.</summary>
    [Fact]
    public async Task A_list_row_names_its_assignee()
    {
        var ana = Guid.NewGuid();
        Resolves((ana, "Ana Souza"));
        var task = Task(ana);

        var names = await Resolver().ResolveForListAsync([task], CancellationToken.None);
        var row = TaskMappers.ToListItemDto(task, names, Now);

        Assert.Equal("Ana Souza", row.Assignee.Name);
    }
}
