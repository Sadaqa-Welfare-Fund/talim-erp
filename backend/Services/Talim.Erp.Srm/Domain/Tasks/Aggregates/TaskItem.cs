using System.Linq.Expressions;
using Ardalis.GuardClauses;
using Talim.Erp.SharedKernel.Common;
using Talim.Erp.SharedKernel.Exceptions;
using Talim.Erp.Srm.Domain.Common;
using Talim.Erp.Srm.Domain.Common.Tags;
using Talim.Erp.Srm.Domain.Tasks.Enums;
using Talim.Erp.Srm.Domain.Tasks.Events;

namespace Talim.Erp.Srm.Domain.Tasks.Aggregates;

/// <summary>
/// A unit of work someone has to do — the fifth SRM aggregate, and the first transversal one: it hangs off a
/// partner, a campaign, a project or a contact, and off exactly one of them. References its task type, its
/// assignee and its owner by id; carries its tags as link children. Audit columns are stamped centrally.
/// <para>
/// The class is <c>TaskItem</c> and not <c>Task</c> only because <c>System.Threading.Tasks.Task</c> owns that
/// name: an aggregate called <c>Task</c> in this namespace makes <c>Task&lt;T&gt;</c> ambiguous in every file
/// that imports it. Everything facing outward — the route, the DTOs, the repository, the permission keys —
/// says "task".
/// </para>
/// <para>
/// Born <see cref="TaskItemStatus.Pending"/>; progress moves only through the guarded transitions below, with
/// blocking as an orthogonal axis. Creation, every transition and a reassigning edit each raise a domain
/// event — and each event ships with its handlers, because an event without a handler fails the Mediator
/// generator.
/// </para>
/// </summary>
public sealed class TaskItem : AuditableEntity, IAggregateRoot
{
    /// <summary>Bounds the <see cref="Title"/> column; the create and update validators refuse a longer title so
    /// it never reaches the database. Slice-local — the max guards this aggregate's own column.</summary>
    public const int MaxTitleLength = 200;

    /// <summary>Bounds <see cref="Description"/>. Matches <c>Project.Description</c>'s width because it is the
    /// same kind of value — free prose a user types about the record — not by coincidence.</summary>
    public const int MaxDescriptionLength = 2000;

    /// <summary>Bounds <see cref="CancellationReason"/> and <see cref="BlockReason"/>. One constant for the two
    /// because they are the same kind of value — free text explaining why a transition happened — and share a
    /// width for that reason rather than by accident. Splitting it later is the explicit act that records a
    /// reason diverging. The column mappings and the validators read this; nothing repeats the number.</summary>
    public const int MaxReasonLength = 1000;

    private readonly List<TaskTag> _tags = new();

    private TaskItem()
    {
    }

    private TaskItem(
        string title, DateTimeOffset dueAt, Guid taskTypeId, Guid assigneeUserId, TaskItemPriority priority)
    {
        Id = Guid.NewGuid();
        Title = title;
        DueAt = dueAt;
        TaskTypeId = taskTypeId;
        AssigneeUserId = assigneeUserId;
        Priority = priority;
        Status = TaskItemStatus.Pending;
    }

    public string Title { get; private set; } = string.Empty;
    public string? Description { get; private set; }

    /// <summary>When the task is due, date and time in one value. The legacy schema split this across a
    /// <c>dueDate</c> string and a <c>dueTime</c> string; one timestamp is the same fact without the parsing.</summary>
    public DateTimeOffset DueAt { get; private set; }

    public TaskItemStatus Status { get; private set; } = TaskItemStatus.Pending;
    public TaskItemPriority Priority { get; private set; } = null!;

    public Guid TaskTypeId { get; private set; }

    /// <summary>Who is responsible. Required — a task without an owner is a note. A bare local user id: it
    /// names a user in the Identity service, so it carries no foreign key and is checked through
    /// <c>IUserDirectory</c> before it is stored.
    /// <para>
    /// Not the same thing as <c>CreatedBy</c>, which the audit interceptor stamps: the assignee is business
    /// data — mutable, filterable, reassignable — and the creator is forensic. Both exist; only this one is
    /// declared here.
    /// </para>
    /// </summary>
    public Guid AssigneeUserId { get; private set; }

    // ── Status-axis audit — who/when/why, stamped by the guarded transitions ─────
    public DateTimeOffset? CompletedOnUtc { get; private set; }
    public string? CancellationReason { get; private set; }
    public Guid? CancelledByUserId { get; private set; }
    public DateTimeOffset? CancelledOnUtc { get; private set; }

    /// <summary>An impediment, orthogonal to the progress status: work that cannot advance for a reason outside
    /// the task. Born false, flipped by <see cref="Block"/>/<see cref="Unblock"/>. Bounded to live phases;
    /// blocks advancing but never aborting — the <c>Project.IsPaused</c> shape.
    /// <para>
    /// A pause and a block are not the same thing, and <see cref="IsOverdue"/> is where the difference shows:
    /// a pause freezes the clock, a block does not.
    /// </para>
    /// </summary>
    public bool IsBlocked { get; private set; }

    // Block audit — the reason, who, and when; set while blocked, cleared on unblock (the permanent record
    // lives in the activity log).
    public string? BlockReason { get; private set; }
    public Guid? BlockedByUserId { get; private set; }
    public DateTimeOffset? BlockedOnUtc { get; private set; }

    // ── The owner reference: exactly one of the four ─────────────────────────────
    // Not four independent links. A task belongs to one thing, and the schema already holds the rest of the
    // chain (Project → Campaign, Project → Partner, Contact → Partner), so naming a project already names its
    // campaign and its partner. Storing all four the way the legacy table did would denormalise a relationship
    // that is already expressed, and go stale the day a project moves campaign.
    public Guid? PartnerId { get; private set; }
    public Guid? CampaignId { get; private set; }
    public Guid? ProjectId { get; private set; }
    public Guid? ContactId { get; private set; }

    /// <summary>
    /// The note whose write created this task, absent on every task created any other way.
    /// <para>
    /// <strong>Provenance, not ownership.</strong> It plays no part in <see cref="RequireExactlyOneOwner"/>, it
    /// does not make a note a fifth owner kind, and nothing about it is a reference the task hangs off — the
    /// four above are still the whole of that. It answers "why does this task exist", which is a different
    /// question from "what is this task about".
    /// </para>
    /// <para>
    /// <strong>Held here rather than on the note</strong>, and the reason is about the other aggregate. A
    /// <c>Note</c> already carries a <c>Guid?</c> naming a task — its owner, meaning <em>this note is about that
    /// task</em>. A second task-shaped identifier there would mean the opposite direction, sit beside the first
    /// with nothing structural telling them apart, and force <c>Note.RequireExactlyOneOwner</c> to know which of
    /// its two task columns to ignore. One nullable column on this class, which already carries four such
    /// references, costs less than corroding the note's documented shape.
    /// </para>
    /// <para>
    /// Set at construction and never afterwards. The pair is created together or not at all, and no operation
    /// re-parents a task onto a different note.
    /// </para>
    /// </summary>
    public Guid? SourceNoteId { get; private set; }

    // The tag references are exposed twice, and neither form is redundant. The navigation is the only shape a
    // query predicate can translate into SQL — the list's tag filter is built on it. The id projection runs in
    // memory and serves the mappers; it cannot appear in a Where clause, so it is not a substitute. Contact's
    // languages carry the same pair for the same reason.
    public IReadOnlyCollection<TaskTag> Tags => _tags;
    public IReadOnlyCollection<Guid> TagIds => _tags.Select(t => t.TagId).ToList();

    /// <summary>
    /// Creates a task from its required core, so the aggregate is valid the moment it exists. The status is not
    /// a parameter — a task is born <see cref="TaskItemStatus.Pending"/> and moves only through its transitions.
    /// Tags are applied afterwards through <see cref="SetTags"/>, the same setter an update uses.
    /// </summary>
    public static TaskItem Create(
        string title,
        DateTimeOffset dueAt,
        DateTimeOffset nowUtc,
        Guid taskTypeId,
        Guid assigneeUserId,
        TaskItemPriority priority,
        string? description = null,
        Guid? partnerId = null,
        Guid? campaignId = null,
        Guid? projectId = null,
        Guid? contactId = null,
        Guid? sourceNoteId = null)
    {
        Guard.Against.NullOrWhiteSpace(title);
        Guard.Against.Default(taskTypeId);
        Guard.Against.Default(assigneeUserId);
        Guard.Against.Null(priority);
        RequireExactlyOneOwner(partnerId, campaignId, projectId, contactId);

        var task = new TaskItem(title.Trim(), dueAt, taskTypeId, assigneeUserId, priority)
        {
            Description = Normalize(description),
            // Not routed through SetOwner: this is provenance, and the owner setter is where the exactly-one
            // rule lives. Passing it through there would put the two concepts in one place.
            SourceNoteId = sourceNoteId is { } source && source != Guid.Empty ? source : null,
        };
        task.SetOwner(partnerId, campaignId, projectId, contactId);
        // Title comes off the task rather than the parameter: the factory trimmed it, and the event should
        // carry what was stored.
        task.RegisterDomainEvent(new TaskCreatedDomainEvent(task.Id, nowUtc, task.AssigneeUserId, task.Title));

        return task;
    }

    // ── Status axis — linear, guarded, terminal at both ends ─────────────────────

    /// <summary>Pending → InProgress. Refused while blocked: an impediment stops the work advancing, which is
    /// the whole point of the axis.</summary>
    public void Start(DateTimeOffset nowUtc)
    {
        RequireNotBlocked("start");
        Require(TaskItemStatus.Pending, "start");
        Status = TaskItemStatus.InProgress;
        RegisterDomainEvent(new TaskStartedDomainEvent(Id, nowUtc));
    }

    /// <summary>InProgress → Completed, stamping when. Terminal: nothing reopens a completed task.</summary>
    public void Complete(DateTimeOffset nowUtc)
    {
        RequireNotBlocked("complete");
        Require(TaskItemStatus.InProgress, "complete");
        Status = TaskItemStatus.Completed;
        CompletedOnUtc = nowUtc;
        RegisterDomainEvent(new TaskCompletedDomainEvent(Id, nowUtc));
    }

    /// <summary>
    /// Pending | InProgress → Cancelled, stamping who, when and optionally why. Terminal.
    /// <para>
    /// Deliberately <em>not</em> guarded on the block: abandoning work is exactly what a blocked task often
    /// needs, and refusing it would leave an impediment as the only way to strand a task forever. Cancelling
    /// ends the block as part of the transition — an aborted thing carries no live impediment — the same move
    /// <c>Project.Reject</c> makes with <c>EndPause</c>.
    /// </para>
    /// </summary>
    public void Cancel(Guid? actorUserId, string? reason, DateTimeOffset nowUtc)
    {
        if (Status == TaskItemStatus.Completed || Status == TaskItemStatus.Cancelled)
        {
            throw new BusinessRuleViolationException($"Cannot cancel a task in {Status.Name} status.");
        }

        var trimmed = Normalize(reason);
        Status = TaskItemStatus.Cancelled;
        CancellationReason = trimmed;
        CancelledByUserId = actorUserId;
        CancelledOnUtc = nowUtc;
        EndBlock();
        RegisterDomainEvent(new TaskCancelledDomainEvent(Id, nowUtc, actorUserId, trimmed));
    }

    // ── Block axis — orthogonal, idempotent, bounded to live phases ──────────────

    /// <summary>Marks the task blocked, recording why, by whom and when. Legal only while the task is live;
    /// blocking an already-blocked task is the state the caller already wants, so it succeeds and announces
    /// nothing rather than overwriting the original block's detail.</summary>
    public void Block(string? reason, Guid? actorUserId, DateTimeOffset nowUtc)
    {
        if (Status != TaskItemStatus.Pending && Status != TaskItemStatus.InProgress)
        {
            throw new BusinessRuleViolationException($"Cannot block a task in {Status.Name} status.");
        }

        if (IsBlocked)
        {
            return;
        }

        var trimmed = Normalize(reason);
        IsBlocked = true;
        BlockReason = trimmed;
        BlockedByUserId = actorUserId;
        BlockedOnUtc = nowUtc;
        RegisterDomainEvent(new TaskBlockedDomainEvent(Id, nowUtc, actorUserId, trimmed));
    }

    /// <summary>Clears the block, leaving the status exactly where it was — which is the reason blocking is an
    /// axis rather than a fifth status.</summary>
    public void Unblock(DateTimeOffset nowUtc)
    {
        // Idempotency first: asking to unblock something that is not blocked is the state the caller already
        // wants, at any status. Guarding before this would turn an unblock on a completed task — today a
        // no-op — into a violation, breaking the idempotency Block and Unblock both promise.
        if (!IsBlocked)
        {
            return;
        }

        // Only a real unblock is bounded. Terminalizing now ends the block — Cancel calls EndBlock and Complete
        // refuses while blocked — so no path reaches here on a terminal task and this cannot fire today. It is
        // here because without it the only thing preventing an unblock event on a finished task is that
        // IsBlocked happens to be false, which is a property of the current transitions rather than a rule.
        // Project.Resume carries the same guard for the same reason.
        if (Status != TaskItemStatus.Pending && Status != TaskItemStatus.InProgress)
        {
            throw new BusinessRuleViolationException($"Cannot unblock a task in {Status.Name} status.");
        }

        EndBlock();
        RegisterDomainEvent(new TaskUnblockedDomainEvent(Id, nowUtc));
    }

    /// <summary>
    /// Replaces the editable data in full — the shape a PUT has. The <see cref="Status"/> is deliberately
    /// absent: a task's progress moves only through its own guarded transitions, never as a side effect of an
    /// edit, which is the same split Partner and Project already follow.
    /// </summary>
    public void Update(
        string title,
        string? description,
        DateTimeOffset dueAt,
        TaskItemPriority priority,
        Guid taskTypeId,
        Guid assigneeUserId,
        DateTimeOffset nowUtc,
        Guid? partnerId = null,
        Guid? campaignId = null,
        Guid? projectId = null,
        Guid? contactId = null)
    {
        Guard.Against.NullOrWhiteSpace(title);
        Guard.Against.Default(taskTypeId);
        Guard.Against.Default(assigneeUserId);
        Guard.Against.Null(priority);
        RequireExactlyOneOwner(partnerId, campaignId, projectId, contactId);

        // The PUT is full-replace, so "the assignee changed" is only knowable here, against the value about to
        // be overwritten — after the assignment the previous holder exists nowhere else.
        var previousAssigneeUserId = AssigneeUserId;

        Title = title.Trim();
        Description = Normalize(description);
        DueAt = dueAt;
        Priority = priority;
        TaskTypeId = taskTypeId;
        AssigneeUserId = assigneeUserId;
        SetOwner(partnerId, campaignId, projectId, contactId);

        if (previousAssigneeUserId != assigneeUserId)
        {
            RegisterDomainEvent(new TaskReassignedDomainEvent(
                Id, nowUtc, previousAssigneeUserId, AssigneeUserId, Title));
        }
    }

    /// <summary>
    /// Records that the task was edited, naming the fields detection saw move — minus the ones that already
    /// announce themselves.
    /// <para>
    /// Separate from <see cref="Update"/> even though that is a single method, and the separation is forced:
    /// the detected field names do not exist until after the mutation, so nothing inside <c>Update</c> could
    /// have them. Keeping the shape identical across all six aggregates is the secondary benefit.
    /// </para>
    /// </summary>
    public void RecordUpdated(DateTimeOffset nowUtc, IReadOnlyCollection<string> detectedFields)
    {
        if (UpdatedFields.Report(detectedFields, FieldsRecordedByTheirOwnEvent) is not { } fields)
        {
            return;
        }

        RegisterDomainEvent(new TaskUpdatedDomainEvent(Id, fields.Names, nowUtc));
    }

    /// <summary><see cref="Update"/> raises <c>TaskReassignedDomainEvent</c> when it moves the assignee, and
    /// that appends its own row — so an edit that moved only the assignee is already recorded and must not add a
    /// redundant line beside it.
    /// <para>
    /// <c>Status</c> is deliberately not listed: it is not excluded, it is unreachable. A task's progress moves
    /// only through its guarded transitions, so an edit cannot touch it and detection cannot report it.
    /// </para></summary>
    private static readonly IReadOnlySet<string> FieldsRecordedByTheirOwnEvent =
        new HashSet<string>(StringComparer.Ordinal) { nameof(AssigneeUserId) };

    /// <summary>Replaces the tag references in full. Duplicates collapse and empty ids are dropped — passing
    /// nothing clears them. A diff through <see cref="TagLinks.Replace"/>: tags the task already carries keep
    /// their link untouched.</summary>
    public void SetTags(IEnumerable<Guid>? tagIds) => TagLinks.Replace(_tags, tagIds, id => new TaskTag(id));

    /// <summary>
    /// Whether a task is late: its due moment has passed and it is not finished. Derived, never stored.
    /// <para>
    /// <strong><see cref="IsBlocked"/> is deliberately absent, and must stay absent.</strong>
    /// <c>Project.IsDelayed</c> excludes a paused project because a pause freezes the clock — a decision to stop
    /// the work and stop being judged for it. A block is the opposite: an impediment nobody chose, and a task
    /// that is both blocked and late is precisely what the person running the board needs to see. Adding the flag
    /// here would turn the board's most urgent signal into its quietest, and breaks a test written for that
    /// purpose.
    /// </para>
    /// <para>
    /// This is the single definition of the rule. It was written twice — here and again as a query expression in
    /// <c>TasksListSpecification</c>, because a method call on the entity has no SQL translation — and the pair
    /// was held together by a parity test. Both readers now take this expression: <see cref="IsOverdue"/>
    /// compiles it for per-row reads, and <see cref="OverdueAsOf"/> hands it to a query provider. The parity test
    /// stays, and now records the decision instead of guarding a duplication.
    /// </para>
    /// </summary>
    private static readonly Expression<Func<TaskItem, DateTimeOffset, bool>> OverdueRule =
        (task, nowUtc) =>
            task.DueAt < nowUtc
            && task.Status != TaskItemStatus.Completed
            && task.Status != TaskItemStatus.Cancelled;

    /// <summary>Compiled once for the process: the per-row read runs for every row of every page, so compiling
    /// the tree per call would make a projection pay for the sharing.</summary>
    private static readonly Func<TaskItem, DateTimeOffset, bool> OverdueRuleCompiled = OverdueRule.Compile();

    /// <summary>Whether this task is overdue at the supplied instant. Computed at read time from the caller's
    /// clock, never stored.</summary>
    public bool IsOverdue(DateTimeOffset nowUtc) => OverdueRuleCompiled(this, nowUtc);

    /// <summary>
    /// A task still to be worked: neither <c>Completed</c> nor <c>Cancelled</c>. The list's <c>liveOnly</c> filter
    /// takes it. The overdue rule applies the same exclusion inside its own tree — EF will not splice this
    /// predicate into that one — so the two are held together by a parity test rather than composed.
    /// </summary>
    public static readonly Expression<Func<TaskItem, bool>> Live =
        task => task.Status != TaskItemStatus.Completed && task.Status != TaskItemStatus.Cancelled;

    /// <summary>
    /// The same rule as a query predicate, with the instant baked in — what a filter or an aggregate count hands
    /// to the database rather than loading rows to ask each in turn.
    /// <para>
    /// The instant is substituted into the shared tree rather than the tree being rewritten around it, so the
    /// predicate the database evaluates is the predicate <see cref="IsOverdue"/> evaluates, by construction.
    /// </para>
    /// </summary>
    public static Expression<Func<TaskItem, bool>> OverdueAsOf(DateTimeOffset nowUtc)
    {
        var task = OverdueRule.Parameters[0];
        var body = new InstantSubstitution(OverdueRule.Parameters[1], nowUtc).Visit(OverdueRule.Body);
        return Expression.Lambda<Func<TaskItem, bool>>(body, task);
    }

    /// <summary>Replaces the rule's <c>nowUtc</c> parameter with a constant, leaving a single-parameter predicate
    /// a query provider can translate. An <c>Invoke</c> of the two-parameter lambda would be simpler to write and
    /// is not reliably translatable.</summary>
    private sealed class InstantSubstitution(ParameterExpression instant, DateTimeOffset value) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) =>
            node == instant ? Expression.Constant(value, typeof(DateTimeOffset)) : base.VisitParameter(node);
    }

    private void SetOwner(Guid? partnerId, Guid? campaignId, Guid? projectId, Guid? contactId)
    {
        PartnerId = Empty(partnerId);
        CampaignId = Empty(campaignId);
        ProjectId = Empty(projectId);
        ContactId = Empty(contactId);
    }

    /// <summary>
    /// A task belongs to exactly one thing. Neither zero nor two.
    /// <para>
    /// Zero is refused for the reason <c>Note</c> refuses it — a task is only ever read from its owner's detail
    /// screen, so an unowned one is assigned and then reachable from nowhere. The legacy "Linked Entity
    /// (Optional)" field permitted the orphan and the product never grew a place to list them. If a personal
    /// to-do is ever wanted, it needs a <em>user</em> as its owner, which is a fifth reference on this
    /// aggregate — not a return to a task that names nothing.
    /// </para>
    /// <para>
    /// The rule also earns a task the right to be an owner itself. A note names a task, and a document will
    /// too; because the task always names one of the four, naming the task transitively names a partner, a
    /// campaign, a project or a contact. Were the orphan legal, a note on such a task would reach nothing above
    /// it and the chain would end in the dark.
    /// </para>
    /// <para>
    /// One guard rather than two: both failures are the caller naming the task's subject wrongly, and reporting
    /// them as unrelated problems would only make them fix it twice.
    /// </para>
    /// <para>
    /// Enforced here rather than by a database check constraint: neither this codebase nor the one it grew from
    /// uses <c>HasCheckConstraint</c> anywhere, and inventing the mechanism for one rule would put the
    /// invariant somewhere nobody looks for invariants.
    /// </para>
    /// </summary>
    private static void RequireExactlyOneOwner(Guid? partnerId, Guid? campaignId, Guid? projectId, Guid? contactId)
    {
        var named = new List<string>(4);
        if (Empty(partnerId) is not null)
        {
            named.Add(nameof(PartnerId));
        }

        if (Empty(campaignId) is not null)
        {
            named.Add(nameof(CampaignId));
        }

        if (Empty(projectId) is not null)
        {
            named.Add(nameof(ProjectId));
        }

        if (Empty(contactId) is not null)
        {
            named.Add(nameof(ContactId));
        }

        if (named.Count == 0)
        {
            throw new BusinessRuleViolationException(
                "A task must reference exactly one owner, but none of PartnerId, CampaignId, ProjectId or " +
                "ContactId was supplied.");
        }

        if (named.Count > 1)
        {
            throw new BusinessRuleViolationException(
                $"A task must reference exactly one owner, but {string.Join(" and ", named)} were supplied.");
        }
    }

    /// <summary>Clears the block detail. The columns are working state, not history — the permanent record of
    /// every block and unblock is in the activity log.</summary>
    private void EndBlock()
    {
        IsBlocked = false;
        BlockReason = null;
        BlockedByUserId = null;
        BlockedOnUtc = null;
    }

    private void Require(TaskItemStatus required, string verb)
    {
        if (Status != required)
        {
            throw new BusinessRuleViolationException($"Cannot {verb} a task in {Status.Name} status.");
        }
    }

    private void RequireNotBlocked(string verb)
    {
        if (IsBlocked)
        {
            throw new BusinessRuleViolationException($"Cannot {verb} a blocked task — unblock it first.");
        }
    }

    /// <summary>An empty id is not a reference — treat it as absent rather than storing a zero Guid that would
    /// then fail its foreign key.</summary>
    private static Guid? Empty(Guid? id) => id is { } value && value != Guid.Empty ? value : null;

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
