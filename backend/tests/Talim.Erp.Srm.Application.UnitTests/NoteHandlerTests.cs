using Ardalis.Result;
using Ardalis.Specification;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Notes.Commands.CreateNote;
using Talim.Erp.Srm.Application.Features.Notes.Commands.RetractNote;
using Talim.Erp.Srm.Application.Features.Notes.Mappers;
using Talim.Erp.Srm.Application.Features.Notes.Queries.ListNotes;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The note write side: every reference the payload names is verified before the note is written, each failure
/// naming its own field — and a retraction is refused unless the caller wrote the note.
/// <para>
/// <see cref="_authorId"/> stands for the caller the request pipeline resolved, not for anything a client sent:
/// the endpoint fills the command's author from <c>ICurrentUserContext.LocalUserId</c>. That is what lets the
/// retraction cases below hand the same id to both sides and have the comparison mean something.
/// </para>
/// </summary>
public class NoteHandlerTests
{
    private readonly Mock<INoteRepository> _repository = new();
    private readonly Mock<IUserDirectory> _users = new();
    private readonly Mock<IPartnerRepository> _partners = new();
    private readonly Mock<ICampaignRepository> _campaigns = new();
    private readonly Mock<IProjectRepository> _projects = new();
    private readonly Mock<IContactRepository> _contacts = new();
    private readonly Mock<ITaskRepository> _tasks = new();
    private readonly Mock<ITaskTypeRepository> _taskTypes = new();
    private readonly Mock<INoteReferenceNameResolver> _names = new();

    private readonly Guid _authorId = Guid.NewGuid();

    /// <summary>Fixed so a follow-up's created task can be asserted against a known instant.</summary>
    private static readonly DateTimeOffset Now = new(2026, 8, 10, 9, 0, 0, TimeSpan.Zero);

    public NoteHandlerTests()
    {
        // The happy path by default; each test spoils exactly the reference it is about.
        _users.Setup(d => d.IsActiveUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _partners.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // The other four owners answer through a by-ids read. Left returning nothing — an unstubbed one would
        // return null and crash the handler on .Count, which says nothing about the code under test. A test
        // that wants one of these found stubs it; the happy paths below attach a partner, which the stub above
        // already reports as existing, so they need no stub of their own.
        _campaigns.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _projects.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _contacts.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _tasks.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _names.Setup(r => r.ResolveAsync(
                It.IsAny<Note>(), It.IsAny<TaskItem?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(NoteReferenceNames.Empty);
        _repository.Setup(r => r.AddAsync(It.IsAny<Note>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Note n, CancellationToken _) => n);

        // The follow-up's two stateful checks, happy by default like the rest. The assignee rides the same
        // IsActiveUserAsync stub the author does, so only the task type needs its own.
        _taskTypes.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _tasks.Setup(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((TaskItem t, CancellationToken _) => t);
    }

    private CreateNoteCommandHandler CreateHandler() => new(
        _repository.Object, _taskTypes.Object, _users.Object, _partners.Object,
        _campaigns.Object, _projects.Object, _contacts.Object, _tasks.Object, _names.Object,
        new FakeTimeProvider(Now), new Mock<ITagRepository>().Object, new Mock<IDocumentRepository>().Object);

    /// <summary>
    /// Any task, standing in for a row the by-ids read found. Its own id is deliberately not forced to match
    /// the one under test: the handler asks whether the lookup returned anything, never what it returned, and a
    /// fixture that reached for the private id setter would be asserting a mechanism the code does not use.
    /// </summary>
    private static TaskItem AnyTask() =>
        TaskItem.Create(
            "Chase the signed MoU",
            new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.Zero),
            Guid.NewGuid(), Guid.NewGuid(), TaskItemPriority.Medium,
            partnerId: Guid.NewGuid());

    private RetractNoteCommandHandler RetractHandler(Guid? actorUserId) =>
        new(_repository.Object, new StubCurrentUser(actorUserId));

    /// <summary>
    /// A note names exactly one owner, so a command that names none is not a payload this handler ever sees —
    /// the validator refuses it first. Defaulting to a partner keeps every case here about what the handler
    /// does: <see cref="_partners"/> already answers "exists" for any id, so the default costs no extra stub.
    /// </summary>
    private CreateNoteCommand Command(
        Guid? partnerId = null, Guid? campaignId = null, Guid? projectId = null, Guid? contactId = null,
        Guid? taskId = null)
    {
        var noOwnerNamed = partnerId is null && campaignId is null && projectId is null
            && contactId is null && taskId is null;

        return new CreateNoteCommand(
            "The kickoff went well; weekly delivery agreed.", _authorId,
            noOwnerNamed ? Guid.NewGuid() : partnerId, campaignId, projectId, contactId, taskId);
    }

    // ── Create ────────────────────────────────────────────────────────────────

    [Fact]
    public async Task Create_WritesTheNote()
    {
        Note? saved = null;
        _repository.Setup(r => r.AddAsync(It.IsAny<Note>(), It.IsAny<CancellationToken>()))
            .Callback((Note n, CancellationToken _) => saved = n)
            .ReturnsAsync((Note n, CancellationToken _) => n);

        var result = await CreateHandler().Handle(Command(), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.NotNull(saved);
        // Attributed to the resolved caller, which is the only author the command can carry.
        Assert.Equal(_authorId, saved.AuthorUserId);
        Assert.Equal("The kickoff went well; weekly delivery agreed.", saved.Body);
    }

    /// <summary>
    /// The pairing the retraction rule rests on: a note written by a caller is retractable by that same caller,
    /// because both sides read the actor from the request context rather than one of them taking it from a
    /// payload. Asserted end to end here — a change that reintroduced a client-supplied author would leave this
    /// passing only by coincidence, and the surrounding cases would catch it.
    /// </summary>
    [Fact]
    public async Task Create_ThenRetract_SucceedsForTheSameCaller()
    {
        Note? saved = null;
        _repository.Setup(r => r.AddAsync(It.IsAny<Note>(), It.IsAny<CancellationToken>()))
            .Callback((Note n, CancellationToken _) => saved = n)
            .ReturnsAsync((Note n, CancellationToken _) => n);

        await CreateHandler().Handle(Command(), CancellationToken.None);

        Assert.NotNull(saved);
        SetupLoad(saved);

        var retraction = await RetractHandler(_authorId)
            .Handle(new RetractNoteCommand(saved.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, retraction.Status);
    }

    /// <summary>
    /// The note comes back carrying the one owner it names and none of the others. The arity rule itself is
    /// not asserted here: a payload naming no owner never reaches this handler, because the validator refuses
    /// it first — see <c>CreateNoteCommandValidatorTests</c>. Were one to reach it anyway, the aggregate would
    /// throw rather than return a failure Result, which is the guard doing its job, not this handler's
    /// contract.
    /// </summary>
    [Fact]
    public async Task Create_ReturnsTheNoteCarryingOnlyItsOwnOwner()
    {
        var partnerId = Guid.NewGuid();

        var result = await CreateHandler().Handle(Command(partnerId: partnerId), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal(partnerId, result.Value.Partner?.Id);
        Assert.Null(result.Value.Campaign);
        Assert.Null(result.Value.Project);
        Assert.Null(result.Value.Contact);
    }

    /// <summary>
    /// Resolving is not the same as being allowed. The caller has a local user — the endpoint would not have
    /// reached this handler otherwise — but that user has since been deactivated, and a token outliving the
    /// deactivation is exactly the case this check exists for.
    /// </summary>
    [Fact]
    public async Task Create_RejectsACallerWhoseUserHasBeenDeactivated()
    {
        _users.Setup(d => d.IsActiveUserAsync(_authorId, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await CreateHandler().Handle(Command(), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Equal(nameof(CreateNoteCommand.AuthorUserId), Assert.Single(result.ValidationErrors).Identifier);
        _repository.Verify(r => r.AddAsync(It.IsAny<Note>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Every owner branch, in one case each. Written as a theory rather than five facts because the five
    /// branches in <c>VerifyOwnerAsync</c> are near-identical copies, and per-owner facts are exactly the shape
    /// that leaves one of them uncovered when a sixth owner arrives — a case has to be added here, or the
    /// enumeration and the switches below stop compiling.
    /// <para>
    /// <strong>The repository assertions are the point, not decoration.</strong> A rejection alone cannot tell a
    /// correct branch from one that queries the wrong repository: every by-ids stub returns empty by default, so
    /// a project branch that asked <c>_campaigns</c> would still find nothing, still reject, and still name the
    /// project — passing a test that only looked at the status and the identifier. Naming which repository was
    /// asked, and which four were not, is what makes that copy/paste fail here.
    /// </para></summary>
    [Theory]
    [InlineData(OwnerKind.Partner)]
    [InlineData(OwnerKind.Campaign)]
    [InlineData(OwnerKind.Project)]
    [InlineData(OwnerKind.Contact)]
    [InlineData(OwnerKind.Task)]
    public async Task Create_RejectsAnUnknownOwner_NamingItAndAskingOnlyItsRepository(OwnerKind owner)
    {
        // The partner read is the one stubbed true by default, so this is the only owner that has to be spoiled;
        // the other four already answer "not found" with the empty list the constructor sets.
        _partners.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await CreateHandler().Handle(CommandFor(owner, Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Equal(IdentifierFor(owner), Assert.Single(result.ValidationErrors).Identifier);
        _repository.Verify(r => r.AddAsync(It.IsAny<Note>(), It.IsAny<CancellationToken>()), Times.Never);
        VerifyOnlyOwnerRepositoryWasAsked(owner);
    }

    /// <summary>The five owners a note can name. Exists so the theory above is exhaustive by construction.</summary>
    public enum OwnerKind
    {
        Partner,
        Campaign,
        Project,
        Contact,
        Task,
    }

    private CreateNoteCommand CommandFor(OwnerKind owner, Guid id) => owner switch
    {
        OwnerKind.Partner => Command(partnerId: id),
        OwnerKind.Campaign => Command(campaignId: id),
        OwnerKind.Project => Command(projectId: id),
        OwnerKind.Contact => Command(contactId: id),
        OwnerKind.Task => Command(taskId: id),
        _ => throw new ArgumentOutOfRangeException(nameof(owner)),
    };

    private static string IdentifierFor(OwnerKind owner) => owner switch
    {
        OwnerKind.Partner => nameof(CreateNoteCommand.PartnerId),
        OwnerKind.Campaign => nameof(CreateNoteCommand.CampaignId),
        OwnerKind.Project => nameof(CreateNoteCommand.ProjectId),
        OwnerKind.Contact => nameof(CreateNoteCommand.ContactId),
        OwnerKind.Task => nameof(CreateNoteCommand.TaskId),
        _ => throw new ArgumentOutOfRangeException(nameof(owner)),
    };

    /// <summary>
    /// The named owner's repository is asked exactly once and the other four are never asked. The second half is
    /// what catches a branch reading the wrong repository; the first half is what catches one that reads none —
    /// a check dropped in a merge would leave the note accepted, but a check silently satisfied by somebody
    /// else's repository would not show up in the status at all.
    /// </summary>
    private void VerifyOnlyOwnerRepositoryWasAsked(OwnerKind owner)
    {
        _partners.Verify(
            r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            owner == OwnerKind.Partner ? Times.Once() : Times.Never());
        _campaigns.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()),
            owner == OwnerKind.Campaign ? Times.Once() : Times.Never());
        _projects.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()),
            owner == OwnerKind.Project ? Times.Once() : Times.Never());
        _contacts.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()),
            owner == OwnerKind.Contact ? Times.Once() : Times.Never());
        _tasks.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()),
            owner == OwnerKind.Task ? Times.Once() : Times.Never());
    }

    [Fact]
    public async Task Create_WritesANoteAgainstAKnownTask()
    {
        var taskId = Guid.NewGuid();
        _tasks.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([AnyTask()]);

        var result = await CreateHandler().Handle(Command(taskId: taskId), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        _repository.Verify(
            r => r.AddAsync(It.Is<Note>(n => n.TaskId == taskId), It.IsAny<CancellationToken>()), Times.Once);
    }

    // ── Follow-up ─────────────────────────────────────────────────────────────

    private static NoteFollowUpInput FollowUp(string? priority = null) => new(
        "Chase the border refusal",
        Now.AddDays(7),
        Guid.NewGuid(),
        Guid.NewGuid(),
        priority);

    /// <summary>Every note written before this change, and every note written without ticking the box.</summary>
    [Fact]
    public async Task Create_WithoutAFollowUp_WritesNoTask()
    {
        var result = await CreateHandler().Handle(Command(), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        _repository.Verify(
            r => r.AddAsync(It.Is<Note>(n => !n.FollowUpRequired && !n.IsIncident), It.IsAny<CancellationToken>()),
            Times.Once);
        _tasks.Verify(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>The pair, and the link between them. The note's id is what the task must name — not any id, the
    /// one the note that was just written carries.</summary>
    [Fact]
    public async Task Create_WithAFollowUp_WritesBothAndLinksThem()
    {
        var partnerId = Guid.NewGuid();
        Note? savedNote = null;
        TaskItem? savedTask = null;
        _repository.Setup(r => r.AddAsync(It.IsAny<Note>(), It.IsAny<CancellationToken>()))
            .Callback((Note n, CancellationToken _) => savedNote = n)
            .ReturnsAsync((Note n, CancellationToken _) => n);
        _tasks.Setup(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()))
            .Callback((TaskItem t, CancellationToken _) => savedTask = t)
            .ReturnsAsync((TaskItem t, CancellationToken _) => t);

        var command = Command(partnerId: partnerId) with { IsIncident = true, FollowUp = FollowUp() };
        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.NotNull(savedNote);
        Assert.NotNull(savedTask);

        Assert.True(savedNote.IsIncident);
        Assert.True(savedNote.FollowUpRequired);

        Assert.Equal(savedNote.Id, savedTask.SourceNoteId);
        Assert.Equal("Chase the border refusal", savedTask.Title);
        Assert.Equal(partnerId, savedTask.PartnerId);
        // The note is the description; the link is what carries it.
        Assert.Null(savedTask.Description);
    }

    /// <summary>
    /// The task the handler just built is handed to the resolver, never left to be read back.
    /// <para>
    /// <c>AddAsync</c> only stages it: the repository's <c>SaveChangesAsync</c> is a no-op and
    /// <c>TransactionBehavior</c> commits after this handler returns, so a lookup at this point queries the
    /// database and finds nothing. The response would then carry <c>followUpRequired: true</c> with
    /// <c>followUp: null</c>, which the contract reads as the task being gone, about one created a line earlier.
    /// Verified as identity, not equality — it must be the very instance that was written.
    /// </para>
    /// </summary>
    [Fact]
    public async Task Create_WithAFollowUp_HandsTheWrittenTaskToTheResolver()
    {
        TaskItem? savedTask = null;
        _tasks.Setup(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()))
            .Callback((TaskItem t, CancellationToken _) => savedTask = t)
            .ReturnsAsync((TaskItem t, CancellationToken _) => t);

        var result = await CreateHandler().Handle(
            Command() with { FollowUp = FollowUp() }, CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.NotNull(savedTask);
        _names.Verify(
            r => r.ResolveAsync(
                It.IsAny<Note>(),
                It.Is<TaskItem?>(t => ReferenceEquals(t, savedTask)),
                It.IsAny<CancellationToken>()),
            Times.Once);

        // And the read-back path is not used at all, so no query can contradict what was handed over.
        _tasks.Verify(
            r => r.ListBySourceNoteIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    /// <summary>A note with no follow-up hands over nothing, so the resolver has no task to report.</summary>
    [Fact]
    public async Task Create_WithoutAFollowUp_HandsTheResolverNoTask()
    {
        var result = await CreateHandler().Handle(Command(), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        _names.Verify(
            r => r.ResolveAsync(It.IsAny<Note>(), null, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    /// <summary>
    /// The owner is copied from the note rather than named again, and it is the note's own — not always the
    /// partner slot.
    /// <para>
    /// Two kinds rather than all four, and the reason is in the code under test: <c>BuildFollowUpTask</c> hands
    /// all four references to <c>TaskItem.Create</c> in one expression with no per-kind branch, so a third and
    /// fourth row would re-run the same line. One partner case and one non-partner case is what distinguishes
    /// "copies the note's owner" from "always writes the partner", which is the only way this can be wrong. The
    /// four kinds themselves are covered where the branch actually exists — <c>TaskItemTests</c>.
    /// </para>
    /// <para>
    /// A fifth row for a task-owned note would not belong here either: that case never reaches the handler,
    /// the validator refusing it first.
    /// </para>
    /// </summary>
    [Theory]
    [InlineData(OwnerKind.Partner)]
    [InlineData(OwnerKind.Campaign)]
    public async Task Create_WithAFollowUp_GivesTheTaskTheNotesOwner(OwnerKind owner)
    {
        var ownerId = Guid.NewGuid();
        if (owner == OwnerKind.Campaign)
        {
            _campaigns.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync([AnyCampaign()]);
        }

        TaskItem? savedTask = null;
        _tasks.Setup(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()))
            .Callback((TaskItem t, CancellationToken _) => savedTask = t)
            .ReturnsAsync((TaskItem t, CancellationToken _) => t);

        var command = CommandFor(owner, ownerId) with { FollowUp = FollowUp() };
        var result = await CreateHandler().Handle(command, CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.NotNull(savedTask);

        if (owner == OwnerKind.Partner)
        {
            Assert.Equal(ownerId, savedTask.PartnerId);
            Assert.Null(savedTask.CampaignId);
        }
        else
        {
            Assert.Equal(ownerId, savedTask.CampaignId);
            Assert.Null(savedTask.PartnerId);
        }
    }

    /// <summary>Any campaign, standing in for a row the by-ids read found — <see cref="AnyTask"/>'s reasoning,
    /// and its id is likewise not forced to match, the handler asking only whether anything came back.</summary>
    private static Campaign AnyCampaign() =>
        Campaign.Create(
            "Winter appeal",
            Now,
            Guid.NewGuid(),
            CampaignPeriod.Create(Now, Now.AddMonths(3)));

    /// <summary>
    /// The atomicity claim, from the only side a unit test can see it: the note is never even constructed when
    /// a follow-up reference fails, so there is nothing for the transaction to roll back.
    /// </summary>
    [Fact]
    public async Task Create_WithAnUnknownTaskType_WritesNothing()
    {
        _taskTypes.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await CreateHandler().Handle(
            Command() with { FollowUp = FollowUp() }, CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == nameof(NoteFollowUpInput.TaskTypeId));
        _repository.Verify(r => r.AddAsync(It.IsAny<Note>(), It.IsAny<CancellationToken>()), Times.Never);
        _tasks.Verify(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// The assignee rides the same active-user seam the author does, so this case has to distinguish them: the
    /// author is accepted and the assignee refused, which is what proves the failure is named for the right
    /// field rather than for whichever check ran first.
    /// </summary>
    [Fact]
    public async Task Create_WithADeactivatedAssignee_WritesNothing()
    {
        var followUp = FollowUp();
        _users.Setup(d => d.IsActiveUserAsync(followUp.AssigneeUserId!.Value, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await CreateHandler().Handle(
            Command() with { FollowUp = followUp }, CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == nameof(NoteFollowUpInput.AssigneeUserId));
        _repository.Verify(r => r.AddAsync(It.IsAny<Note>(), It.IsAny<CancellationToken>()), Times.Never);
        _tasks.Verify(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Priority is never inferred from the incident flag. The frontend prefills High when the box is ticked and
    /// leaves the field editable; a server that derived it too would overwrite a deliberate choice and make
    /// that field a lie. An incident with an explicit Low is exactly that collision.
    /// </summary>
    [Fact]
    public async Task Create_AnIncidentWithAnExplicitPriority_KeepsTheCallersChoice()
    {
        TaskItem? savedTask = null;
        _tasks.Setup(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()))
            .Callback((TaskItem t, CancellationToken _) => savedTask = t)
            .ReturnsAsync((TaskItem t, CancellationToken _) => t);

        var command = Command() with { IsIncident = true, FollowUp = FollowUp(priority: "Low") };
        await CreateHandler().Handle(command, CancellationToken.None);

        Assert.Equal(TaskItemPriority.Low, savedTask!.Priority);
    }

    /// <summary>Absent priority defaults to Medium — the task endpoint's rule, unchanged and not re-decided
    /// here.</summary>
    [Fact]
    public async Task Create_WithNoPriority_DefaultsToMedium()
    {
        TaskItem? savedTask = null;
        _tasks.Setup(r => r.AddAsync(It.IsAny<TaskItem>(), It.IsAny<CancellationToken>()))
            .Callback((TaskItem t, CancellationToken _) => savedTask = t)
            .ReturnsAsync((TaskItem t, CancellationToken _) => t);

        await CreateHandler().Handle(Command() with { FollowUp = FollowUp() }, CancellationToken.None);

        Assert.Equal(TaskItemPriority.Medium, savedTask!.Priority);
    }

    // ── Retract ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task Retract_SucceedsForTheAuthor()
    {
        var note = Note.Create("Regretted.", _authorId, partnerId: Guid.NewGuid());
        SetupLoad(note);

        var result = await RetractHandler(_authorId).Handle(new RetractNoteCommand(note.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        _repository.Verify(r => r.DeleteAsync(note, It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// <strong>403, not 404.</strong> The caller can already read this note in the list — the same permission
    /// covers both — so answering not-found would conceal nothing and cost them the one message that explains
    /// the refusal. Asserted explicitly because it is the decision: a later "simplification" to a 404 has to
    /// break this test to happen.
    /// </summary>
    [Fact]
    public async Task Retract_ForbidsSomebodyElsesNote()
    {
        var note = Note.Create("Not yours.", _authorId, partnerId: Guid.NewGuid());
        SetupLoad(note);

        var result = await RetractHandler(Guid.NewGuid())
            .Handle(new RetractNoteCommand(note.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Forbidden, result.Status);
        _repository.Verify(r => r.DeleteAsync(It.IsAny<Note>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>An unresolved actor is nobody, and nobody is not the author — a refusal, not a crash.</summary>
    [Fact]
    public async Task Retract_ForbidsAnUnresolvedActor()
    {
        var note = Note.Create("Anonymous caller.", _authorId, partnerId: Guid.NewGuid());
        SetupLoad(note);

        var result = await RetractHandler(null).Handle(new RetractNoteCommand(note.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Forbidden, result.Status);
    }

    [Fact]
    public async Task Retract_ReturnsNotFoundForAnUnknownId()
    {
        _repository.Setup(r => r.GetVisibleByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Note?)null);

        var result = await RetractHandler(_authorId)
            .Handle(new RetractNoteCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    /// <summary>The load goes through the visibility-aware read, never the inherited key lookup — which is what
    /// makes a retracted note a deterministic 404 rather than whatever the change tracker happens to hold.</summary>
    [Fact]
    public async Task Retract_LoadsThroughTheVisibilityAwareRead()
    {
        var note = Note.Create("Loaded.", _authorId, partnerId: Guid.NewGuid());
        SetupLoad(note);

        await RetractHandler(_authorId).Handle(new RetractNoteCommand(note.Id), CancellationToken.None);

        _repository.Verify(r => r.GetVisibleByIdAsync(note.Id, It.IsAny<CancellationToken>()), Times.Once);
        _repository.Verify(
            r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── List ──────────────────────────────────────────────────────────────────

    [Fact]
    public async Task List_ReturnsTheNoteWholeAndTheFilteredTotal()
    {
        var first = Note.Create("First", _authorId, partnerId: Guid.NewGuid());
        var second = Note.Create("Second", _authorId, partnerId: Guid.NewGuid());
        _repository.Setup(r => r.ListAsync(It.IsAny<ISpecification<Note>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([first, second]);
        _repository.Setup(r => r.CountAsync(It.IsAny<ISpecification<Note>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(7);
        _names.Setup(r => r.ResolveForListAsync(It.IsAny<IEnumerable<Note>>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(NoteReferenceNames.Empty);

        var result = await new ListNotesQueryHandler(_repository.Object, _names.Object)
            .Handle(new ListNotesQuery(PageSize: 2), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal(2, result.Value.Items.Count);
        // The total describes the filter, not the page.
        Assert.Equal(7, result.Value.TotalCount);
        Assert.Equal(["First", "Second"], result.Value.Items.Select(n => n.Body));
    }

    private void SetupLoad(Note note) =>
        _repository.Setup(r => r.GetVisibleByIdAsync(note.Id, It.IsAny<CancellationToken>())).ReturnsAsync(note);

    /// <summary>The acting user, as the request context would supply it. A null id is a caller the pipeline
    /// could not resolve to a local user.</summary>
    private sealed class StubCurrentUser(Guid? localUserId) : ICurrentUserContext
    {
        public Guid? LocalUserId { get; private set; } = localUserId;

        public void Resolve(Guid? id) => LocalUserId = id;
    }

    /// <summary>A clock pinned to one instant, so a follow-up's created task can be asserted against a known
    /// moment. Declared here rather than shared, as the project and task handler tests each keep their own.</summary>
    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
