using Talim.Erp.SharedKernel.Exceptions;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;
using Talim.Erp.Srm.Domain.Tasks.Events;

namespace Talim.Erp.Srm.Domain.UnitTests;

public class TaskItemTests
{
    private static readonly DateTimeOffset Due = new(2026, 8, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// A task with the required core and a partner as its owner. The partner is the default rather than a
    /// parameter every caller repeats: a task must name exactly one owner, so a test that is not *about* the
    /// owner still has to supply one, and the cheapest owner to state is the root of the chain. Passing any
    /// other owner explicitly overrides it — the caller then supplies the only one it names.
    /// </summary>
    private static TaskItem Create(
        Guid? partnerId = null, Guid? campaignId = null, Guid? projectId = null, Guid? contactId = null)
    {
        var noOwnerNamed = partnerId is null && campaignId is null && projectId is null && contactId is null;

        return TaskItem.Create(
            "Review partner application", Due, Now, Guid.NewGuid(), Guid.NewGuid(), TaskItemPriority.Medium,
            partnerId: noOwnerNamed ? Guid.NewGuid() : partnerId,
            campaignId: campaignId, projectId: projectId, contactId: contactId);
    }

    [Fact]
    public void Create_IsBornPending_AndTrims()
    {
        var task = TaskItem.Create(
            "  Call the partner  ", Due, Now, Guid.NewGuid(), Guid.NewGuid(), TaskItemPriority.High,
            partnerId: Guid.NewGuid());

        Assert.Equal("Call the partner", task.Title);
        Assert.Equal(TaskItemStatus.Pending, task.Status);
        Assert.Equal(TaskItemPriority.High, task.Priority);
        Assert.Empty(task.Tags);
    }

    [Fact]
    public void Create_BlankDescription_BecomesNull()
    {
        var task = TaskItem.Create(
            "Call", Due, Now, Guid.NewGuid(), Guid.NewGuid(), TaskItemPriority.Low, description: "   ",
            partnerId: Guid.NewGuid());

        Assert.Null(task.Description);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_MissingTitle_Throws(string title)
    {
        Assert.ThrowsAny<ArgumentException>(() => TaskItem.Create(
            title, Due, Now, Guid.NewGuid(), Guid.NewGuid(), TaskItemPriority.Medium,
            partnerId: Guid.NewGuid()));
    }

    [Fact]
    public void Create_MissingTaskTypeOrAssignee_Throws()
    {
        Assert.ThrowsAny<ArgumentException>(() => TaskItem.Create(
            "Call", Due, Now, Guid.Empty, Guid.NewGuid(), TaskItemPriority.Medium,
            partnerId: Guid.NewGuid()));
        Assert.ThrowsAny<ArgumentException>(() => TaskItem.Create(
            "Call", Due, Now, Guid.NewGuid(), Guid.Empty, TaskItemPriority.Medium,
            partnerId: Guid.NewGuid()));
    }

    // ── The exactly-one-owner rule ────────────────────────────────────────────

    [Fact]
    public void Create_WithNoOwner_Throws()
    {
        var ex = Assert.Throws<BusinessRuleViolationException>(() => TaskItem.Create(
            "Review partner application", Due, Now, Guid.NewGuid(), Guid.NewGuid(), TaskItemPriority.Medium));

        // The message names what was expected, not what was supplied — there is nothing supplied to name.
        Assert.Contains("exactly one owner", ex.Message);
    }

    [Fact]
    public void Create_WithOneOwner_KeepsOnlyThatOne()
    {
        var campaignId = Guid.NewGuid();

        var task = Create(campaignId: campaignId);

        Assert.Equal(campaignId, task.CampaignId);
        Assert.Null(task.PartnerId);
        Assert.Null(task.ProjectId);
        Assert.Null(task.ContactId);
    }

    [Fact]
    public void Create_WithTwoOwners_Throws()
    {
        var ex = Assert.Throws<BusinessRuleViolationException>(() =>
            Create(projectId: Guid.NewGuid(), contactId: Guid.NewGuid()));

        Assert.Contains(nameof(TaskItem.ProjectId), ex.Message);
        Assert.Contains(nameof(TaskItem.ContactId), ex.Message);
    }

    [Fact]
    public void Update_WithTwoOwners_Throws()
    {
        var task = Create();

        Assert.Throws<BusinessRuleViolationException>(() => task.Update(
            "Call", null, Due, TaskItemPriority.Medium, Guid.NewGuid(), Guid.NewGuid(), Now,
            partnerId: Guid.NewGuid(), campaignId: Guid.NewGuid()));
    }

    /// <summary>An empty Guid is not a reference — it must not count towards the rule, and it must not be
    /// stored as a zero id that would then fail its foreign key. Under the exactly-one rule that makes an
    /// all-empty payload indistinguishable from naming no owner at all, which is what it is.</summary>
    [Fact]
    public void Create_EmptyGuidOwnersOnly_ThrowsAsIfNoneWereSupplied()
    {
        Assert.Throws<BusinessRuleViolationException>(() =>
            Create(partnerId: Guid.Empty, campaignId: Guid.Empty));
    }

    /// <summary>An empty Guid alongside a real owner is dropped rather than counted as a second one.</summary>
    [Fact]
    public void Create_EmptyGuidBesideARealOwner_IsTreatedAsAbsent()
    {
        var projectId = Guid.NewGuid();

        var task = Create(projectId: projectId, campaignId: Guid.Empty);

        Assert.Equal(projectId, task.ProjectId);
        Assert.Null(task.CampaignId);
    }

    // ── Update ────────────────────────────────────────────────────────────────

    [Fact]
    public void Update_ReplacesEditableFields()
    {
        var task = Create();
        var newType = Guid.NewGuid();
        var newAssignee = Guid.NewGuid();
        var later = Due.AddDays(3);

        task.Update("  Follow up  ", " context ", later, TaskItemPriority.Urgent, newType, newAssignee, Now,
            partnerId: Guid.NewGuid());

        Assert.Equal("Follow up", task.Title);
        Assert.Equal("context", task.Description);
        Assert.Equal(later, task.DueAt);
        Assert.Equal(TaskItemPriority.Urgent, task.Priority);
        Assert.Equal(newType, task.TaskTypeId);
        Assert.Equal(newAssignee, task.AssigneeUserId);
    }

    /// <summary>The status moves only through its own transitions. An edit that could change it would let a
    /// PUT bypass the guarded machine entirely.</summary>
    [Fact]
    public void Update_LeavesStatusUntouched()
    {
        var task = Create();

        task.Update("Follow up", null, Due, TaskItemPriority.Low, Guid.NewGuid(), Guid.NewGuid(), Now,
            partnerId: Guid.NewGuid());

        Assert.Equal(TaskItemStatus.Pending, task.Status);
    }

    [Fact]
    public void Update_ReplacesTheOwner()
    {
        var task = Create(partnerId: Guid.NewGuid());
        var projectId = Guid.NewGuid();

        task.Update("Follow up", null, Due, TaskItemPriority.Low, Guid.NewGuid(), Guid.NewGuid(), Now,
            projectId: projectId);

        Assert.Null(task.PartnerId);
        Assert.Equal(projectId, task.ProjectId);
    }

    /// <summary>Detaching is not an operation. An update that names no owner is refused, and — because the
    /// guard runs before anything is assigned — it leaves the whole task as it was, not half-updated.</summary>
    [Fact]
    public void Update_WithNoOwner_ThrowsAndLeavesTheTaskUntouched()
    {
        var partnerId = Guid.NewGuid();
        var task = Create(partnerId: partnerId);

        Assert.Throws<BusinessRuleViolationException>(() =>
            task.Update("Follow up", null, Due, TaskItemPriority.Low, Guid.NewGuid(), Guid.NewGuid(), Now));

        Assert.Equal(partnerId, task.PartnerId);
        Assert.Equal("Review partner application", task.Title);
    }

    // ── Reassignment ──────────────────────────────────────────────────────────

    [Fact]
    public void Update_ChangingTheAssignee_RaisesTheReassignedEvent()
    {
        var task = Create();
        var previousAssignee = task.AssigneeUserId;
        var newAssignee = Guid.NewGuid();

        task.Update("  Follow up  ", null, Due, TaskItemPriority.Low, Guid.NewGuid(), newAssignee, Now,
            partnerId: Guid.NewGuid());

        var reassigned = Assert.Single(task.DomainEvents.OfType<TaskReassignedDomainEvent>());
        Assert.Equal(task.Id, reassigned.TaskId);
        Assert.Equal(Now, reassigned.OccurredOnUtc);
        Assert.Equal(previousAssignee, reassigned.PreviousAssigneeUserId);
        Assert.Equal(newAssignee, reassigned.NewAssigneeUserId);

        // The trimmed title, off the task — what was stored, not what was typed.
        Assert.Equal("Follow up", reassigned.Title);
    }

    /// <summary>The PUT is full-replace, so every save passes the assignee. Only a genuine change may raise
    /// the event — otherwise every edit of any field would notify the assignee about nothing.</summary>
    [Fact]
    public void Update_KeepingTheAssignee_RaisesNoReassignedEvent()
    {
        var task = Create();
        var sameAssignee = task.AssigneeUserId;

        task.Update("Different title", "new context", Due.AddDays(9), TaskItemPriority.Urgent,
            Guid.NewGuid(), sameAssignee, Now, campaignId: Guid.NewGuid());

        Assert.Empty(task.DomainEvents.OfType<TaskReassignedDomainEvent>());
    }

    [Fact]
    public void Update_Refused_RaisesNoReassignedEvent()
    {
        var task = Create();

        Assert.Throws<BusinessRuleViolationException>(() =>
            task.Update("Follow up", null, Due, TaskItemPriority.Low, Guid.NewGuid(), Guid.NewGuid(), Now));

        Assert.Empty(task.DomainEvents.OfType<TaskReassignedDomainEvent>());
    }

    // ── Tags ──────────────────────────────────────────────────────────────────

    [Fact]
    public void SetTags_ReplacesTheWholeSet()
    {
        var task = Create();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        task.SetTags([first]);
        task.SetTags([second]);

        Assert.Equal([second], task.TagIds);
    }

    [Fact]
    public void SetTags_DeDuplicatesAndDropsEmptyIds()
    {
        var task = Create();
        var tagId = Guid.NewGuid();

        task.SetTags([tagId, tagId, Guid.Empty]);

        Assert.Equal([tagId], task.TagIds);
    }

    [Fact]
    public void SetTags_LeavesHeldLinksUntouched()
    {
        var task = Create();
        var kept = Guid.NewGuid();
        task.SetTags([kept]);
        var held = task.Tags.Single();

        task.SetTags([kept, Guid.NewGuid()]);

        Assert.Same(held, task.Tags.Single(t => t.TagId == kept));
    }

    [Fact]
    public void SetTags_WithNothing_ClearsThem()
    {
        var task = Create();
        task.SetTags([Guid.NewGuid()]);

        task.SetTags(null);

        Assert.Empty(task.Tags);
    }

    // ── Source note — provenance, not ownership ─────────────────────────────────

    [Fact]
    public void Create_KeepsTheSourceNote()
    {
        var noteId = Guid.NewGuid();

        var task = TaskItem.Create(
            "Chase the border refusal", Due, Now, Guid.NewGuid(), Guid.NewGuid(), TaskItemPriority.High,
            partnerId: Guid.NewGuid(), sourceNoteId: noteId);

        Assert.Equal(noteId, task.SourceNoteId);
    }

    /// <summary>Every task not created by a note write has none, which is most of them.</summary>
    [Fact]
    public void Create_WithoutASourceNote_LeavesItAbsent()
    {
        Assert.Null(Create().SourceNoteId);
    }

    /// <summary>An all-zeroes id is not a reference. Storing it would produce a row whose foreign key names
    /// nothing, which fails at the database instead of here.</summary>
    [Fact]
    public void Create_TreatsAnEmptySourceNoteAsAbsent()
    {
        var task = TaskItem.Create(
            "Unrelated", Due, Now, Guid.NewGuid(), Guid.NewGuid(), TaskItemPriority.Medium,
            partnerId: Guid.NewGuid(), sourceNoteId: Guid.Empty);

        Assert.Null(task.SourceNoteId);
    }

    /// <summary>The source note plays no part in the owner rule: a task carrying one still needs exactly one of
    /// the four, and still refuses two.</summary>
    [Fact]
    public void Create_WithASourceNote_StillRequiresExactlyOneOwner()
    {
        Assert.Throws<BusinessRuleViolationException>(() => TaskItem.Create(
            "No owner", Due, Now, Guid.NewGuid(), Guid.NewGuid(), TaskItemPriority.Medium,
            sourceNoteId: Guid.NewGuid()));

        Assert.Throws<BusinessRuleViolationException>(() => TaskItem.Create(
            "Two owners", Due, Now, Guid.NewGuid(), Guid.NewGuid(), TaskItemPriority.Medium,
            partnerId: Guid.NewGuid(), contactId: Guid.NewGuid(), sourceNoteId: Guid.NewGuid()));
    }
}
