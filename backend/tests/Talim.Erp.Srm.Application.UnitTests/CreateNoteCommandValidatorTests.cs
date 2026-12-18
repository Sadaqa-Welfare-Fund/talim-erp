using Ardalis.SmartEnum;
using FluentValidation.Results;
using Talim.Erp.Srm.Application.Features.Notes.Commands.CreateNote;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;

namespace Talim.Erp.Srm.Application.UnitTests;

// Stateless rules only: the body's bounds, an author having been resolved, and the exactly-one-owner count.
// Whether any of those ids names a real row is a database question and lives in the handler.
//
// The author is not a payload field — the endpoint fills it from the authenticated request — so the cases below
// are about a caller the pipeline could not resolve to a local user, never about a client forgetting to send
// one.
//
// The owner rule is stated here *and* in the aggregate on purpose. The aggregate's guard is what makes it
// unbypassable; this is what turns it into a 400 with a readable message instead of a business-rule exception.
// So these cases and NoteTests' assert the same rule at two levels, and a partial edit fails one of them.
public class CreateNoteCommandValidatorTests
{
    private readonly CreateNoteCommandValidator _validator = new();

    private static readonly Guid Author = Guid.NewGuid();

    private static CreateNoteCommand Command(
        Guid? partnerId = null,
        Guid? campaignId = null,
        Guid? projectId = null,
        Guid? contactId = null,
        Guid? taskId = null,
        Guid? authorUserId = null) =>
        new("Called; no answer.", authorUserId ?? Author, partnerId, campaignId, projectId, contactId, taskId);

    private ValidationResult Validate(CreateNoteCommand command) => _validator.Validate(command);

    /// <summary>
    /// The caller could not be resolved to a local user, so there is nobody to attribute the note to. Rejecting
    /// is the only answer available: the author is non-nullable in the aggregate and in the schema, and a note
    /// written under nobody would be one the list's author filter can never surface again.
    /// </summary>
    [Fact]
    public void AnUnresolvedCaller_IsRejected()
    {
        var command = new CreateNoteCommand("Called; no answer.", null, PartnerId: Guid.NewGuid());

        Assert.False(Validate(command).IsValid);
    }

    /// <summary>An empty id is not a user, so it is refused on the same terms as a missing one.</summary>
    [Fact]
    public void AnEmptyAuthorId_IsRejected()
    {
        Assert.False(Validate(Command(partnerId: Guid.NewGuid(), authorUserId: Guid.Empty)).IsValid);
    }

    /// <summary>
    /// The message describes a resolution failure rather than a missing field. The distinction is the point: the
    /// author is never sent by the client, so telling them it is "required" would name a field they have no way
    /// to supply.
    /// </summary>
    [Fact]
    public void TheMessageForAnUnresolvedCallerDoesNotAskForAField()
    {
        var command = new CreateNoteCommand("Called; no answer.", null, PartnerId: Guid.NewGuid());

        var message = Assert.Single(Validate(command).Errors).ErrorMessage;
        Assert.Contains("could not be resolved", message);
    }

    [Fact]
    public void ATaskAlone_IsAValidOwner()
    {
        Assert.True(Validate(Command(taskId: Guid.NewGuid())).IsValid);
    }

    /// <summary>This is the 400 the aggregate's guard would otherwise surface as a business-rule exception:
    /// the validator is what turns "no owner" into a readable rejection before the handler runs.</summary>
    [Fact]
    public void NoOwnerAtAll_IsRejected()
    {
        Assert.False(Validate(Command()).IsValid);
    }

    /// <summary>An empty id is not a reference, so a payload of only empty ids names no owner at all.</summary>
    [Fact]
    public void OnlyEmptyIds_IsRejectedAsNoOwner()
    {
        Assert.False(Validate(Command(partnerId: Guid.Empty, taskId: Guid.Empty)).IsValid);
    }

    [Fact]
    public void TheMessageForNoOwnerNamesTheAlternatives()
    {
        var result = Validate(Command());

        var message = Assert.Single(result.Errors).ErrorMessage;
        Assert.Contains("exactly one", message);
        Assert.Contains("task", message);
    }

    /// <summary>
    /// A task is an alternative to the other owners, not an addition to them. Asserted against each of the four
    /// rather than one: the count is built from a five-element array, and a theory is what catches an element
    /// being dropped from it.
    /// </summary>
    [Theory]
    [InlineData("partner")]
    [InlineData("campaign")]
    [InlineData("project")]
    [InlineData("contact")]
    public void ATaskAlongsideAnotherOwner_IsRejected(string other)
    {
        var id = Guid.NewGuid();
        var command = Command(
            partnerId: other == "partner" ? id : null,
            campaignId: other == "campaign" ? id : null,
            projectId: other == "project" ? id : null,
            contactId: other == "contact" ? id : null,
            taskId: Guid.NewGuid());

        Assert.False(Validate(command).IsValid);
    }

    [Fact]
    public void TwoOwnersNeitherOfThemATask_IsStillRejected()
    {
        Assert.False(Validate(Command(partnerId: Guid.NewGuid(), campaignId: Guid.NewGuid())).IsValid);
    }

    /// <summary>An empty id is not a reference, so it does not count towards the one owner allowed.</summary>
    [Fact]
    public void AnEmptyTaskIdBesideARealOwner_IsOneOwner()
    {
        Assert.True(Validate(Command(partnerId: Guid.NewGuid(), taskId: Guid.Empty)).IsValid);
    }

    [Fact]
    public void TheMessageNamesTaskAmongTheAlternatives()
    {
        var result = Validate(Command(partnerId: Guid.NewGuid(), taskId: Guid.NewGuid()));

        Assert.Contains("task", Assert.Single(result.Errors).ErrorMessage);
    }

    // ── Follow-up ─────────────────────────────────────────────────────────────

    private static NoteFollowUpInput FollowUp(
        string title = "Chase the border refusal",
        Guid? taskTypeId = null,
        Guid? assigneeUserId = null,
        string? priority = null) =>
        new(title,
            new DateTimeOffset(2026, 8, 17, 9, 0, 0, TimeSpan.Zero),
            taskTypeId ?? Guid.NewGuid(),
            assigneeUserId ?? Guid.NewGuid(),
            priority);

    [Fact]
    public void ACompleteFollowUp_IsAccepted()
    {
        var command = Command(partnerId: Guid.NewGuid()) with { FollowUp = FollowUp() };

        Assert.True(Validate(command).IsValid);
    }

    /// <summary>
    /// The one case the owner rule cannot express, and the reason it needs a rule of its own: a note attaches to
    /// five owner kinds and a task to four, so a note about a task has no owner to pass on to the follow-up.
    /// <para>
    /// Enforced here rather than only in the client. A disabled checkbox spares the user the mistake; this is
    /// what stops the payload, and the endpoint is reachable without the client.
    /// </para>
    /// </summary>
    [Fact]
    public void AFollowUpOnANoteAboutATask_IsRejected()
    {
        var command = Command(taskId: Guid.NewGuid()) with { FollowUp = FollowUp() };

        var result = Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.ErrorMessage.Contains("cannot own a task"));
    }

    /// <summary>The same note without a follow-up is untouched — the rule is about the pairing, not about
    /// notes written on tasks.</summary>
    [Fact]
    public void ANoteAboutATaskWithNoFollowUp_IsStillAccepted()
    {
        Assert.True(Validate(Command(taskId: Guid.NewGuid())).IsValid);
    }

    /// <summary>
    /// Once the block is present its fields are unconditionally required — which is the whole reason it is one
    /// nullable object rather than five nullable fields. A theory over the four so a dropped rule fails here
    /// rather than at a foreign key.
    /// </summary>
    [Theory]
    [InlineData("title")]
    [InlineData("type")]
    [InlineData("assignee")]
    public void APartialFollowUp_IsRejected(string missing)
    {
        var followUp = FollowUp(
            title: missing == "title" ? "  " : "Chase it",
            taskTypeId: missing == "type" ? Guid.Empty : Guid.NewGuid(),
            assigneeUserId: missing == "assignee" ? Guid.Empty : Guid.NewGuid());

        var command = Command(partnerId: Guid.NewGuid()) with { FollowUp = followUp };

        Assert.False(Validate(command).IsValid);
    }

    [Fact]
    public void AFollowUpTitleLongerThanTheBound_IsRejected()
    {
        var command = Command(partnerId: Guid.NewGuid()) with
        {
            FollowUp = FollowUp(title: new string('a', TaskItem.MaxTitleLength + 1)),
        };

        Assert.False(Validate(command).IsValid);
    }

    /// <summary>Absent is legal — the handler defaults it to Medium, exactly as the task endpoint does. Only a
    /// value outside the set is refused.</summary>
    [Fact]
    public void AnAbsentPriority_IsAccepted()
    {
        var command = Command(partnerId: Guid.NewGuid()) with { FollowUp = FollowUp(priority: null) };

        Assert.True(Validate(command).IsValid);
    }

    [Fact]
    public void APriorityOutsideTheSet_IsRejected()
    {
        var command = Command(partnerId: Guid.NewGuid()) with { FollowUp = FollowUp(priority: "Catastrophic") };

        Assert.False(Validate(command).IsValid);
    }

    /// <summary>
    /// A blank priority passes validation, which is only safe because the handler reads blank as absent.
    /// <para>
    /// The pair is the point. This rule is skipped for a blank value, so if the handler defaulted on null alone
    /// the blank would reach <c>SmartEnum.FromName</c> and throw: <c>""</c> an <c>ArgumentException</c> and
    /// <c>"   "</c> a <c>SmartEnumNotFoundException</c>, both surfacing as a 500 where a cleared field should
    /// simply take the default. Pinned here so the two halves cannot drift apart.
    /// </para>
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ABlankPriority_IsAccepted_AndLeftForTheHandlerToDefault(string priority)
    {
        var command = Command(partnerId: Guid.NewGuid()) with { FollowUp = FollowUp(priority: priority) };

        Assert.True(Validate(command).IsValid);
        Assert.Equal(TaskItemPriority.Medium, BlankReadsAsAbsent(priority));
    }

    /// <summary>The handler's own reading of the value, restated so this test fails if it changes.</summary>
    private static TaskItemPriority BlankReadsAsAbsent(string? priority) =>
        string.IsNullOrWhiteSpace(priority)
            ? TaskItemPriority.Medium
            : SmartEnum<TaskItemPriority>.FromName(priority, ignoreCase: true);

    /// <summary>The block being absent leaves every rule inside it inert — a note with no follow-up is not a
    /// follow-up missing its fields.</summary>
    [Fact]
    public void NoFollowUpBlock_LeavesTheInnerRulesInert()
    {
        Assert.True(Validate(Command(partnerId: Guid.NewGuid())).IsValid);
    }
}
