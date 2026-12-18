using Talim.Erp.Srm.Application.Common.Tags;
using Ardalis.Result;
using Ardalis.Specification;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Tasks.Commands.CreateTask;
using Talim.Erp.Srm.Application.Features.Tasks.Commands.UpdateTask;
using Talim.Erp.Srm.Application.Features.Tasks.Mappers;
using Talim.Erp.Srm.Application.Features.Tasks.Queries.ListTasks;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The task write side: every reference the payload names is verified before the task is persisted, each
/// failure naming its own field, and the edit never touches the status.
/// </summary>
public class TaskHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Due = Now.AddDays(3);

    private readonly Mock<ITaskRepository> _repository = new();
    private readonly Mock<ITaskTypeRepository> _taskTypes = new();
    private readonly Mock<ITagRepository> _tags = new();
    private readonly Mock<IUserDirectory> _users = new();
    private readonly Mock<IPartnerRepository> _partners = new();
    private readonly Mock<ICampaignRepository> _campaigns = new();
    private readonly Mock<IProjectRepository> _projects = new();
    private readonly Mock<IContactRepository> _contacts = new();
    private readonly Mock<ITaskCatalogueNameResolver> _names = new();
    private readonly TimeProvider _clock = new FakeTimeProvider(Now);

    private readonly Guid _taskTypeId = Guid.NewGuid();
    private readonly Guid _assigneeId = Guid.NewGuid();

    public TaskHandlerTests()
    {
        // The happy path by default; each test spoils exactly the reference it is about.
        _taskTypes.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _users.Setup(d => d.IsActiveUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _partners.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _names.Setup(r => r.ResolveAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(TaskCatalogueNames.Empty);
        _repository.Setup(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((TaskItem t, CancellationToken _) => t);
    }

    private CreateTaskCommandHandler CreateHandler() => new(
        _repository.Object, _taskTypes.Object, _tags.Object, _users.Object, _partners.Object,
        _campaigns.Object, _projects.Object, _contacts.Object, _names.Object, _clock);

    private UpdateTaskCommandHandler UpdateHandler() => new(
        _repository.Object, _taskTypes.Object, _tags.Object, _users.Object, _partners.Object,
        _campaigns.Object, _projects.Object, _contacts.Object, _names.Object, _clock,
        new StubAggregateChangeProbe());

    /// <summary>
    /// A task names exactly one owner, so a command that names none is not a payload this handler ever sees —
    /// the validator refuses it first. Defaulting to a partner keeps every case here about what the handler
    /// does: <see cref="_partners"/> already answers "exists" for any id, so the default costs no extra stub.
    /// </summary>
    private CreateTaskCommand Command(
        Guid? partnerId = null, Guid? campaignId = null, Guid? projectId = null, Guid? contactId = null,
        IReadOnlyList<Guid>? tagIds = null)
    {
        var noOwnerNamed = partnerId is null && campaignId is null && projectId is null && contactId is null;

        return new CreateTaskCommand(
            "Review partner application", Due, _taskTypeId, _assigneeId, null, null,
            noOwnerNamed ? Guid.NewGuid() : partnerId, campaignId, projectId, contactId, tagIds);
    }

    /// <summary>A full-replace update carrying the required core and the one owner it must name.</summary>
    private UpdateTaskCommand UpdateCommand(
        Guid taskId, string? priority = null, Guid? partnerId = null, IReadOnlyList<Guid>? tagIds = null,
        Guid? assigneeId = null) =>
        new(taskId, "Follow up", Due, _taskTypeId, assigneeId ?? _assigneeId, priority,
            PartnerId: partnerId ?? Guid.NewGuid(), TagIds: tagIds);

    private TaskItem ExistingTask() =>
        TaskItem.Create("Existing", Due, Now, _taskTypeId, _assigneeId, TaskItemPriority.Medium,
            partnerId: Guid.NewGuid());

    // ── Create ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Create_PersistsATaskBornPending()
    {
        TaskItem? saved = null;
        _repository.Setup(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()))
            .Callback((TaskItem t, CancellationToken _) => saved = t)
            .ReturnsAsync((TaskItem t, CancellationToken _) => t);

        var result = await CreateHandler().Handle(Command(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(saved);
        Assert.Equal(TaskItemStatus.Pending, saved.Status);
        Assert.Equal(TaskItemPriority.Medium, saved.Priority);
        Assert.Equal("Pending", result.Value.Status.Id);
    }

    /// <summary>
    /// Provenance is asserted by the act that creates the pair, never claimed by a caller afterwards. A task
    /// write that could name any note as its cause would let a client fabricate a relationship the note never
    /// produced, and nothing could tell a fabricated link from a real one.
    /// <para>
    /// Both halves are asserted because either alone is weak. The behavioural half — a task created here has no
    /// source — would keep passing if the field were added and simply left unmapped. The structural half is
    /// what fails the day somebody adds it to the payload, which is the change this is guarding against.
    /// </para>
    /// </summary>
    [Fact]
    public async Task Create_RecordsNoSourceNote_AndTheCommandCannotCarryOne()
    {
        TaskItem? saved = null;
        _repository.Setup(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()))
            .Callback((TaskItem t, CancellationToken _) => saved = t)
            .ReturnsAsync((TaskItem t, CancellationToken _) => t);

        await CreateHandler().Handle(Command(), CancellationToken.None);

        Assert.Null(saved!.SourceNoteId);
        Assert.DoesNotContain(
            typeof(CreateTaskCommand).GetProperties(),
            p => p.Name.Contains("Note", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Create_UnknownTaskType_ReturnsInvalidNamingIt()
    {
        _taskTypes.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await CreateHandler().Handle(Command(), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == nameof(CreateTaskCommand.TaskTypeId));
        _repository.Verify(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_InactiveAssignee_ReturnsInvalidNamingIt()
    {
        _users.Setup(d => d.IsActiveUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await CreateHandler().Handle(Command(), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == nameof(CreateTaskCommand.AssigneeUserId));
    }

    [Fact]
    public async Task Create_UnknownPartner_ReturnsInvalidNamingIt()
    {
        _partners.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await CreateHandler().Handle(Command(partnerId: Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == nameof(CreateTaskCommand.PartnerId));
    }

    [Fact]
    public async Task Create_UnknownCampaign_ReturnsInvalidNamingIt()
    {
        _campaigns.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var result = await CreateHandler().Handle(Command(campaignId: Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == nameof(CreateTaskCommand.CampaignId));
    }

    [Fact]
    public async Task Create_UnknownProject_ReturnsInvalidNamingIt()
    {
        _projects.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var result = await CreateHandler().Handle(Command(projectId: Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == nameof(CreateTaskCommand.ProjectId));
    }

    [Fact]
    public async Task Create_UnknownContact_ReturnsInvalidNamingIt()
    {
        _contacts.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var result = await CreateHandler().Handle(Command(contactId: Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == nameof(CreateTaskCommand.ContactId));
    }

    /// <summary>Every supplied tag must come back from the lookup — a partial match means one of them does not
    /// exist, and attaching the rest silently would lose the caller's intent.</summary>
    [Fact]
    public async Task Create_UnknownTag_ReturnsInvalidNamingTheTags()
    {
        var known = Tag.Create("Follow-up");
        _tags.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([known]);

        var result = await CreateHandler().Handle(
            Command(tagIds: [known.Id, Guid.NewGuid()]), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == nameof(CreateTaskCommand.TagIds));
    }

    /// <summary>
    /// Exactly one owner is named, so exactly one repository is asked. The other three are never touched — the
    /// verification the old "no owner queries nothing" case used to make, now stated where it still holds. A
    /// handler that asked all four regardless would pass a happy-path test and cost three round trips a write.
    /// </summary>
    [Fact]
    public async Task Create_QueriesOnlyTheRepositoryForTheOwnerItNames()
    {
        await CreateHandler().Handle(Command(partnerId: Guid.NewGuid()), CancellationToken.None);

        _partners.Verify(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Once);
        _campaigns.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
        _projects.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
        _contacts.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── Update ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Update_UnknownId_ReturnsNotFound()
    {
        _repository.Setup(r => r.GetWithTagsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((TaskItem?)null);

        var result = await UpdateHandler().Handle(
            UpdateCommand(Guid.NewGuid()),
            CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    /// <summary>The status moves only through its own endpoint. This is the test that would catch an edit path
    /// quietly gaining a status parameter.</summary>
    [Fact]
    public async Task Update_LeavesTheStatusUntouched()
    {
        var task = ExistingTask();
        _repository.Setup(r => r.GetWithTagsAsync(task.Id, It.IsAny<CancellationToken>())).ReturnsAsync(task);

        var result = await UpdateHandler().Handle(
            UpdateCommand(task.Id, priority: "Urgent"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(TaskItemStatus.Pending, task.Status);
        Assert.Equal("Pending", result.Value.Status.Id);
        Assert.Equal("Urgent", result.Value.Priority.Id);
    }

    /// <summary>Loading through GetWithTagsAsync is what keeps the full-replace honest: a root-only load would
    /// let SetTags clear against an empty collection and erase the task's tags.</summary>
    [Fact]
    public async Task Update_LoadsTheTaskWithItsTags()
    {
        var task = ExistingTask();
        _repository.Setup(r => r.GetWithTagsAsync(task.Id, It.IsAny<CancellationToken>())).ReturnsAsync(task);

        await UpdateHandler().Handle(
            UpdateCommand(task.Id), CancellationToken.None);

        _repository.Verify(r => r.GetWithTagsAsync(task.Id, It.IsAny<CancellationToken>()), Times.Once);
        _repository.Verify(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── Rule A: retired tags ─────────────────────────────────────────────────

    private void KnownTags(params Tag[] known) =>
        _tags.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(known);

    [Fact]
    public async Task Create_WithARetiredTag_ReturnsInvalid()
    {
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(retired);

        var result = await CreateHandler().Handle(Command(tagIds: [retired.Id]), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.ErrorMessage == TagAssignment.RetiredTagsMessage);
    }

    /// <summary>An edit unrelated to tags re-sends the retired tag the task already carries — and must
    /// succeed. This is what passing the held set protects: without it every old task would become uneditable
    /// the moment one of its tags was retired.</summary>
    [Fact]
    public async Task Update_KeepingAHeldRetiredTag_Succeeds()
    {
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(retired);
        var task = ExistingTask();
        task.SetTags([retired.Id]);
        _repository.Setup(r => r.GetWithTagsAsync(task.Id, It.IsAny<CancellationToken>())).ReturnsAsync(task);

        var result = await UpdateHandler().Handle(
            UpdateCommand(task.Id, tagIds: [retired.Id]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal([retired.Id], task.TagIds);
    }

    [Fact]
    public async Task Update_AddingARetiredTag_ReturnsInvalidAndLeavesTheTags()
    {
        var retired = Tag.Create("Legacy", isActive: false);
        var held = Tag.Create("Follow-up");
        KnownTags(retired, held);
        var task = ExistingTask();
        task.SetTags([held.Id]);
        _repository.Setup(r => r.GetWithTagsAsync(task.Id, It.IsAny<CancellationToken>())).ReturnsAsync(task);

        var result = await UpdateHandler().Handle(
            UpdateCommand(task.Id, tagIds: [held.Id, retired.Id]), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Equal([held.Id], task.TagIds);
    }

    [Fact]
    public async Task Update_WithNoTags_ClearsThem()
    {
        var task = ExistingTask();
        task.SetTags([Guid.NewGuid()]);
        _repository.Setup(r => r.GetWithTagsAsync(task.Id, It.IsAny<CancellationToken>())).ReturnsAsync(task);

        await UpdateHandler().Handle(
            UpdateCommand(task.Id), CancellationToken.None);

        Assert.Empty(task.Tags);
    }

    [Fact]
    public async Task Update_ReassigningToAnInactiveUser_ReturnsInvalid()
    {
        var task = ExistingTask();
        _repository.Setup(r => r.GetWithTagsAsync(task.Id, It.IsAny<CancellationToken>())).ReturnsAsync(task);
        _users.Setup(d => d.IsActiveUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await UpdateHandler().Handle(
            UpdateCommand(task.Id, assigneeId: Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == nameof(UpdateTaskCommand.AssigneeUserId));
    }

    [Fact]
    public async Task Update_KeepingAnAssigneeWhoWasSinceDeactivated_IsAccepted()
    {
        // The assignee was deactivated or deleted after the task was assigned: editing anything else on the task
        // must not be blocked behind a reassignment. Only a new or changed assignee has to be active.
        var task = ExistingTask();
        _repository.Setup(r => r.GetWithTagsAsync(task.Id, It.IsAny<CancellationToken>())).ReturnsAsync(task);
        _users.Setup(d => d.IsActiveUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await UpdateHandler().Handle(
            UpdateCommand(task.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal("Follow up", task.Title);
    }

    // ── List ──────────────────────────────────────────────────────────────────

    [Fact]
    public async Task List_UnknownStatusName_ReturnsInvalidNamingTheValue()
    {
        var result = await ListHandler().Handle(new ListTasksQuery(Status: "Blocked"), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.ErrorMessage.Contains("Blocked"));
    }

    [Fact]
    public async Task List_UnknownPriorityName_ReturnsInvalidNamingTheValue()
    {
        var result = await ListHandler().Handle(new ListTasksQuery(Priority: "Critical"), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.ErrorMessage.Contains("Critical"));
    }

    [Fact]
    public async Task List_ReportsTheTotalFromTheSameSpecAsThePage()
    {
        var page = new List<TaskItem> { ExistingTask() };
        _repository.Setup(r => r.ListAsync(It.IsAny<ISpecification<TaskItem>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(page);
        _repository.Setup(r => r.CountAsync(It.IsAny<ISpecification<TaskItem>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(42);
        _names.Setup(r => r.ResolveForListAsync(It.IsAny<IEnumerable<TaskItem>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(TaskCatalogueNames.Empty);

        var result = await ListHandler().Handle(new ListTasksQuery(PageSize: 1), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);
        Assert.Equal(42, result.Value.TotalCount);
    }

    /// <summary>A row carries the description in full. It costs the query nothing — the list specification takes
    /// no projection, so EF already materialises the column — and the legacy table renders it truncated under
    /// the title, which is the client's clipping to do.</summary>
    [Fact]
    public async Task List_RowsCarryTheDescription()
    {
        var described = TaskItem.Create(
            "Review", Due, Now, _taskTypeId, _assigneeId, TaskItemPriority.Medium,
            description: "Check the due-diligence pack before the call.",
            partnerId: Guid.NewGuid());
        var bare = ExistingTask();
        SetupPage(described, bare);

        var result = await ListHandler().Handle(new ListTasksQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            "Check the due-diligence pack before the call.",
            result.Value.Items.Single(i => i.Id == described.Id).Description);

        // Absent stays absent — not an empty string.
        Assert.Null(result.Value.Items.Single(i => i.Id == bare.Id).Description);
    }

    /// <summary>A row says the work is stuck and carries its description; the block's reason, actor and
    /// timestamp are paperwork the list does not show — the row type has no field for them at all.</summary>
    [Fact]
    public async Task List_RowsReportBlockedWithoutTheBlockDetail()
    {
        var task = TaskItem.Create(
            "Review", Due, Now, _taskTypeId, _assigneeId, TaskItemPriority.Medium, description: "context",
            partnerId: Guid.NewGuid());
        task.Block("waiting on partner documents", Guid.NewGuid(), Now);
        SetupPage(task);

        var result = await ListHandler().Handle(new ListTasksQuery(), CancellationToken.None);

        var row = Assert.Single(result.Value.Items);
        Assert.True(row.IsBlocked);
        Assert.Equal("context", row.Description);
    }

    /// <summary>Captures both specifications the handler builds (page and count) and drives them over a finished
    /// task, so a <c>LiveOnly</c> dropped between the query and the specification cannot pass as a filter that
    /// matches everything.</summary>
    [Fact]
    public async Task List_LiveOnly_ReachesThePageAndTheCountSpecifications()
    {
        var captured = new List<ISpecification<TaskItem>>();
        _repository.Setup(r => r.ListAsync(It.IsAny<ISpecification<TaskItem>>(), It.IsAny<CancellationToken>()))
            .Callback<ISpecification<TaskItem>, CancellationToken>((spec, _) => captured.Add(spec))
            .ReturnsAsync([]);
        _repository.Setup(r => r.CountAsync(It.IsAny<ISpecification<TaskItem>>(), It.IsAny<CancellationToken>()))
            .Callback<ISpecification<TaskItem>, CancellationToken>((spec, _) => captured.Add(spec))
            .ReturnsAsync(0);
        _names.Setup(r => r.ResolveForListAsync(It.IsAny<IEnumerable<TaskItem>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(TaskCatalogueNames.Empty);
        var open = ExistingTask();
        var finished = ExistingTask();
        finished.Start(Now);
        finished.Complete(Now);

        var result = await ListHandler().Handle(new ListTasksQuery(LiveOnly: true), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, captured.Count);
        Assert.All(captured, spec => Assert.Equal([open.Id], spec.Evaluate([open, finished]).Select(t => t.Id)));
    }

    private void SetupPage(params TaskItem[] tasks)
    {
        _repository.Setup(r => r.ListAsync(It.IsAny<ISpecification<TaskItem>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(tasks.ToList());
        _repository.Setup(r => r.CountAsync(It.IsAny<ISpecification<TaskItem>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(tasks.Length);
        _names.Setup(r => r.ResolveForListAsync(It.IsAny<IEnumerable<TaskItem>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(TaskCatalogueNames.Empty);
    }

    private ListTasksQueryHandler ListHandler() => new(_repository.Object, _names.Object, _clock);

    /// <summary>A fixed clock, so the overdue flag on a mapped row is a fact of the fixture rather than of the
    /// moment the test ran.</summary>
    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
