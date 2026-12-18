using System.Linq.Expressions;
using Ardalis.GuardClauses;
using Talim.Erp.SharedKernel.Common;
using Talim.Erp.SharedKernel.Exceptions;
using Talim.Erp.Srm.Domain.Common;
using Talim.Erp.Srm.Domain.Common.Tags;
using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Projects.Events;
using Talim.Erp.Srm.Domain.Projects.ValueObjects;

namespace Talim.Erp.Srm.Domain.Projects.Aggregates;

/// <summary>
/// Project — the on-the-ground work a partner delivers under a campaign, in a country. References Campaign,
/// Partner, Country, ProjectType and Currency by id. Carries a computed, unique <see cref="Code"/>
/// (`YEAR-CAMPAIGNTYPE-COUNTRY-NN`), a frozen exchange rate, typed delivery goals, and an approval-gated status
/// machine (Draft → Proposal → Planned → InProgress → Completed, with Reject/Cancel). The transition methods stay
/// action-based; a single status router endpoint names the target and routes to the matching one. Audit columns
/// are stamped centrally.
/// </summary>
public sealed class Project : AuditableEntity, IAggregateRoot
{
    private readonly List<ProjectTag> _tags = new();

    private Project()
    {
    }

    /// <summary>The earliest program year a project may carry — a stable business floor, checked in the domain.
    /// The dynamic ceiling (current year + horizon) needs the clock and lives in the create validator.</summary>
    public const int MinProjectYear = 2025;

    /// <summary>Bounds <see cref="PauseReason"/>, <see cref="RejectionReason"/> and
    /// <see cref="CancellationReason"/>. One constant for the three because they are the same kind of value —
    /// free text explaining why a transition happened — and share a width for that reason rather than by
    /// accident. Splitting it later is the explicit act that records a reason diverging. The column mappings and
    /// the validators read this; nothing repeats the number.</summary>
    public const int MaxReasonLength = 1000;

    private Project(
        string title, string code, int year, long sequenceInCampaign, Guid projectTypeId, Guid campaignId,
        Guid partnerId, Guid countryId, ProjectPeriod period, ProjectPriority priority, Guid currencyId,
        decimal exchangeRateToBase)
    {
        Id = Guid.NewGuid();
        Title = title;
        Code = code;
        Year = year;
        SequenceInCampaign = sequenceInCampaign;
        ProjectTypeId = projectTypeId;
        CampaignId = campaignId;
        PartnerId = partnerId;
        CountryId = countryId;
        Period = period;
        Priority = priority;
        CurrencyId = currencyId;
        ExchangeRateToBase = exchangeRateToBase;
        Status = ProjectStatus.Draft;
    }

    public string Code { get; private set; } = string.Empty;

    /// <summary>The program year the code's <c>YEAR</c> segment is composed from — a stated business year,
    /// independent of the start date. Stamped at creation; editing it belongs to the code-regeneration flow.</summary>
    public int Year { get; private set; }

    public long SequenceInCampaign { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    /// <summary>Optional reference to the Cities catalogue (replacing the retired free-text region).
    /// Whether it belongs to the project's country is the handlers' coherence check.</summary>
    public Guid? CityId { get; private set; }

    public Guid ProjectTypeId { get; private set; }
    public Guid CampaignId { get; private set; }
    public Guid PartnerId { get; private set; }
    public Guid CountryId { get; private set; }
    public Guid CurrencyId { get; private set; }
    public Guid? ManagerUserId { get; private set; }

    public ProjectPeriod Period { get; private set; } = null!;
    public ProjectPriority Priority { get; private set; } = null!;
    public ProjectStatus Status { get; private set; } = ProjectStatus.Draft;

    /// <summary>Health axis, orthogonal to the progress status: an explicit human pause. Born false, flipped by
    /// <see cref="Pause"/>/<see cref="Resume"/>. Bounded to live phases; blocks advancing but never aborting.</summary>
    public bool IsPaused { get; private set; }

    // Pause audit — the reason, who, and when; set while paused, cleared on resume (the permanent record lives
    // in the activity log).
    public string? PauseReason { get; private set; }
    public Guid? PausedByUserId { get; private set; }
    public DateTimeOffset? PausedOnUtc { get; private set; }

    public decimal ExchangeRateToBase { get; private set; }
    public int? TargetQty { get; private set; }
    public int? BeneficiaryCount { get; private set; }

    // Transition audit — who/when/why, stamped by the guarded transitions.
    public Guid? ApprovedByUserId { get; private set; }
    public DateTimeOffset? ApprovedOnUtc { get; private set; }
    public string? RejectionReason { get; private set; }
    public string? CancellationReason { get; private set; }
    public Guid? CancelledByUserId { get; private set; }
    public DateTimeOffset? CancelledOnUtc { get; private set; }

    // The navigation for the list filter, the projection for mappers and the write-path check of which tags the
    // project already holds. The project's one child collection: anything loading it for a write must include it.
    public IReadOnlyCollection<ProjectTag> Tags => _tags;
    public IReadOnlyCollection<Guid> TagIds => _tags.Select(t => t.TagId).ToList();

    /// <summary>Creates a Draft project from its required core. The code and sequence are computed by the
    /// handler (a Postgres sequence + generator) and passed in; a project never generates its own.</summary>
    public static Project Create(
        string title,
        string code,
        int year,
        long sequenceInCampaign,
        DateTimeOffset nowUtc,
        Guid projectTypeId,
        Guid campaignId,
        Guid partnerId,
        Guid countryId,
        ProjectPeriod period,
        ProjectPriority priority,
        Guid currencyId,
        decimal exchangeRateToBase,
        Guid? cityId = null,
        string? description = null,
        Guid? managerUserId = null,
        int? targetQty = null,
        int? beneficiaryCount = null)
    {
        Guard.Against.NullOrWhiteSpace(title);
        Guard.Against.NullOrWhiteSpace(code);
        Guard.Against.OutOfRange(year, nameof(year), MinProjectYear, int.MaxValue);
        Guard.Against.Default(projectTypeId);
        Guard.Against.Default(campaignId);
        Guard.Against.Default(partnerId);
        Guard.Against.Default(countryId);
        Guard.Against.Null(period);
        Guard.Against.Null(priority);
        Guard.Against.Default(currencyId);
        Guard.Against.NegativeOrZero(exchangeRateToBase);
        GuardGoal(targetQty, nameof(targetQty));
        GuardGoal(beneficiaryCount, nameof(beneficiaryCount));

        var project = new Project(
            title.Trim(), code, year, sequenceInCampaign, projectTypeId, campaignId, partnerId, countryId, period,
            priority, currencyId, exchangeRateToBase)
        {
            CityId = cityId,
            Description = Normalize(description),
            ManagerUserId = managerUserId,
            TargetQty = targetQty,
            BeneficiaryCount = beneficiaryCount,
        };

        project.RegisterDomainEvent(new ProjectCreatedDomainEvent(project.Id, nowUtc));

        // A project born with a real manager announces the assignment — same act, same commit, and the
        // event is what tells the manager (an empty Guid is not a reference, so it announces nothing).
        if (managerUserId is { } newManager && newManager != Guid.Empty)
        {
            project.RegisterDomainEvent(new ProjectManagerAssignedDomainEvent(
                project.Id, nowUtc, previousManagerUserId: null, newManager, project.Title));
        }

        return project;
    }

    /// <summary>Full-replaces the editable detail slice — title, priority, the delivering partner, the delivery
    /// goals, region, description and manager. This is the only surface a <c>PUT</c> touches: it changes no
    /// identity (code/sequence), no status, no code-feeding reference (campaign/country/type/period — the code is
    /// composed from those, partner is NOT among them) and no frozen money base (currency/rate), so the computed
    /// code and the money context can never desynchronise through an edit. A detail edit is not a lifecycle move
    /// and raises no lifecycle event — but the manager reference inside it points at a person, so an edit that
    /// genuinely moves it to a real user announces the assignment (keeping, clearing, or an empty Guid raise
    /// nothing; the diff must live here, the PUT being full-replace).</summary>
    public void SetDetails(
        string title, ProjectPriority priority, Guid partnerId, Guid? cityId, string? description,
        Guid? managerUserId, int? targetQty, int? beneficiaryCount, DateTimeOffset nowUtc)
    {
        Guard.Against.NullOrWhiteSpace(title);
        Guard.Against.Null(priority);
        Guard.Against.Default(partnerId);
        GuardGoal(targetQty, nameof(targetQty));
        GuardGoal(beneficiaryCount, nameof(beneficiaryCount));

        var previousManagerUserId = ManagerUserId;

        Title = title.Trim();
        Priority = priority;
        PartnerId = partnerId;
        CityId = cityId;
        Description = Normalize(description);
        ManagerUserId = managerUserId;
        TargetQty = targetQty;
        BeneficiaryCount = beneficiaryCount;

        if (managerUserId is { } newManager && newManager != Guid.Empty && newManager != previousManagerUserId)
        {
            RegisterDomainEvent(new ProjectManagerAssignedDomainEvent(
                Id, nowUtc, previousManagerUserId, newManager, Title));
        }
    }

    /// <summary>Replaces the tag references in full — diffed, so a tag the project keeps keeps its link row.
    /// Whether each id exists, and whether a retired one may be added, is the handlers' check.</summary>
    public void SetTags(IEnumerable<Guid>? tagIds) => TagLinks.Replace(_tags, tagIds, id => new ProjectTag(id));

    /// <summary>Whether the project is open-ended — derived from the absence of an end date, never stored.</summary>
    public bool IsOngoing => Period.EndDate is null;

    /// <summary>Replaces the project's period (start required, end optional). Safe to edit the start: the code's
    /// year is the frozen <see cref="Year"/>, not the start, so this desyncs nothing. Rebuilds via
    /// <see cref="ProjectPeriod.Create"/>, which guards <c>start &lt;= end</c> when an end is given. No domain
    /// event — a detail edit is not a lifecycle move.</summary>
    public void SetPeriod(DateTimeOffset startDate, DateTimeOffset? endDate) =>
        Period = ProjectPeriod.Create(startDate, endDate);

    /// <summary>
    /// Records that the project was edited, naming the fields detection saw move — minus the ones that already
    /// announce themselves.
    /// <para>
    /// Called after the setters rather than by one of them: a full replace runs every setter unconditionally,
    /// so "what changed" is only knowable once they have all finished.
    /// </para>
    /// </summary>
    public void RecordUpdated(DateTimeOffset nowUtc, IReadOnlyCollection<string> detectedFields)
    {
        if (UpdatedFields.Report(detectedFields, FieldsRecordedByTheirOwnEvent) is not { } fields)
        {
            return;
        }

        RegisterDomainEvent(new ProjectUpdatedDomainEvent(Id, fields.Names, nowUtc));
    }

    /// <summary><see cref="SetDetails"/> raises <c>ProjectManagerAssignedDomainEvent</c> when it moves the
    /// manager, and that appends its own row — so an edit that moved only the manager is already recorded and
    /// must not add a redundant line beside it.
    /// <para>
    /// The tell for growing this list: every setter on this aggregate that takes a <c>nowUtc</c> is a setter
    /// that raises an event.
    /// </para></summary>
    private static readonly IReadOnlySet<string> FieldsRecordedByTheirOwnEvent =
        new HashSet<string>(StringComparer.Ordinal) { nameof(ManagerUserId) };

    // ── Guarded, data-carrying transitions ────────────────────────────────────
    //   Submit   Draft -> Proposal
    //   Approve  Proposal -> Planned       (stamps actor + time)
    //   Reject   Proposal -> Rejected      (stamps the reason; the actor reaches the activity log, not a column)
    //   Start    Planned -> InProgress
    //   Complete InProgress -> Completed
    //   Cancel   Draft|Proposal|Planned|InProgress -> Cancelled  (stamps reason + actor)
    // The method names stay action-based; the states they set are the app-vocabulary values. Each raises its event
    // after the guard + state change, so a rejected move announces nothing. They are routed by the status endpoint.

    public void Submit(DateTimeOffset nowUtc)
    {
        Require(ProjectStatus.Draft, "submit");
        Status = ProjectStatus.Proposal;
        RegisterDomainEvent(new ProjectSubmittedDomainEvent(Id, nowUtc));
    }

    public void Approve(Guid? actorUserId, DateTimeOffset nowUtc)
    {
        RequireNotPaused("approve");
        Require(ProjectStatus.Proposal, "approve");
        Status = ProjectStatus.Planned;
        ApprovedByUserId = actorUserId;
        ApprovedOnUtc = nowUtc;
        RegisterDomainEvent(new ProjectApprovedDomainEvent(Id, nowUtc, actorUserId));
    }

    public void Reject(Guid? actorUserId, string reason, DateTimeOffset nowUtc)
    {
        Guard.Against.NullOrWhiteSpace(reason);
        Require(ProjectStatus.Proposal, "reject");
        Status = ProjectStatus.Rejected;
        RejectionReason = reason.Trim();
        EndPause();
        RegisterDomainEvent(new ProjectRejectedDomainEvent(Id, nowUtc, actorUserId, reason.Trim()));
    }

    public void Start(DateTimeOffset nowUtc)
    {
        RequireNotPaused("start");
        Require(ProjectStatus.Planned, "start");
        Status = ProjectStatus.InProgress;
        RegisterDomainEvent(new ProjectStartedDomainEvent(Id, nowUtc));
    }

    public void Complete(DateTimeOffset nowUtc)
    {
        RequireNotPaused("complete");
        Require(ProjectStatus.InProgress, "complete");
        Status = ProjectStatus.Completed;
        RegisterDomainEvent(new ProjectCompletedDomainEvent(Id, nowUtc));
    }

    public void Cancel(Guid? actorUserId, string? reason, DateTimeOffset nowUtc)
    {
        if (Status == ProjectStatus.Completed || Status == ProjectStatus.Rejected || Status == ProjectStatus.Cancelled)
        {
            throw new BusinessRuleViolationException($"Cannot cancel a project in {Status.Name} status.");
        }

        var trimmed = Normalize(reason);
        Status = ProjectStatus.Cancelled;
        CancellationReason = trimmed;
        CancelledByUserId = actorUserId;
        CancelledOnUtc = nowUtc;
        EndPause();
        RegisterDomainEvent(new ProjectCancelledDomainEvent(Id, nowUtc, actorUserId, trimmed));
    }

    // ── Health axis (orthogonal to progress) ──────────────────────────────────
    //   Pause / Resume flip IsPaused. Pause is bounded to live phases (Proposal/Planned/InProgress) and carries an
    //   audit (reason/actor/time). Idempotent: a no-op flip raises no event. Pause blocks advancing (Approve/Start/
    //   Complete), never aborting (Reject/Cancel pass while paused).

    public void Pause(string? reason, Guid? actorUserId, DateTimeOffset nowUtc)
    {
        if (Status != ProjectStatus.Proposal && Status != ProjectStatus.Planned && Status != ProjectStatus.InProgress)
        {
            throw new BusinessRuleViolationException($"Cannot pause a project in {Status.Name} status.");
        }
        if (IsPaused)
        {
            return;
        }

        var trimmed = Normalize(reason);
        IsPaused = true;
        PauseReason = trimmed;
        PausedByUserId = actorUserId;
        PausedOnUtc = nowUtc;
        RegisterDomainEvent(new ProjectPausedDomainEvent(Id, nowUtc, actorUserId, trimmed));
    }

    public void Resume(DateTimeOffset nowUtc)
    {
        // Idempotency first: asking to un-pause something that is not paused is the state the caller already
        // wants, at any status. Guarding before this would turn a resume on a Draft — today a no-op — into a
        // violation, breaking the idempotency Pause and Resume both promise.
        if (!IsPaused)
        {
            return;
        }

        // Only a real resume is bounded. Terminalizing now ends the pause, so a terminal project can no longer
        // be paused and this cannot fire through the transitions — it is here because without it the only thing
        // preventing a resume event on a finished project is that IsPaused happens to be false.
        if (Status != ProjectStatus.Proposal && Status != ProjectStatus.Planned && Status != ProjectStatus.InProgress)
        {
            throw new BusinessRuleViolationException($"Cannot resume a project in {Status.Name} status.");
        }

        EndPause();
        RegisterDomainEvent(new ProjectResumedDomainEvent(Id, nowUtc));
    }

    /// <summary>A delivery goal may be absent or zero, but never negative. Written out rather than delegated to
    /// <c>Guard.Against.Negative</c>, which has no nullable overload — forcing a value through it would mean
    /// asserting non-null on a field whose absence is meaningful and distinct from zero. Zero is deliberately
    /// allowed: both project validators publish <c>&gt;= 0</c>, and a stricter domain would reject input the app
    /// layer accepts.</summary>
    private static void GuardGoal(int? value, string parameterName)
    {
        if (value is < 0)
        {
            throw new ArgumentOutOfRangeException(
                parameterName, value, "A delivery goal may not be negative.");
        }
    }

    /// <summary>Clears the whole pause axis — the flag and all three audit fields. Used by <see cref="Resume"/>
    /// and by the terminal transitions: a project that has ended has no health to report, and a terminal row
    /// left carrying <see cref="IsPaused"/> would be published as paused by every read that exposes it. One
    /// helper rather than two copies so a fourth pause field cannot be cleared in one place and forgotten in the
    /// other. The permanent record of the pause stays in the activity log.</summary>
    private void EndPause()
    {
        IsPaused = false;
        PauseReason = null;
        PausedByUserId = null;
        PausedOnUtc = null;
    }

    /// <summary>
    /// Delay is derived, never stored: an end that has passed while the project is not yet terminal and is not
    /// paused. An ongoing project (no end) is never delayed, and a paused project is never delayed — the pause
    /// freezes the clock.
    /// <para>
    /// This is the single definition of that rule, written as an expression tree so the two readers that need it
    /// can share it: <see cref="IsDelayed"/> evaluates it per row for a read projection, and
    /// <see cref="DelayedAsOf"/> hands it to the database to count in one aggregate. Stating it twice — once in
    /// C# and once as a query predicate — is the failure this shape exists to prevent: a rule changed on one side
    /// only makes a header disagree with the rows beneath it, with nothing thrown, nothing visibly wrong, and no
    /// test failing unless one was written to compare the two.
    /// </para>
    /// </summary>
    private static readonly Expression<Func<Project, DateTimeOffset, bool>> DelayedRule =
        (project, nowUtc) =>
            project.Period.EndDate != null
            && project.Period.EndDate < nowUtc
            && project.Status != ProjectStatus.Completed
            && project.Status != ProjectStatus.Rejected
            && project.Status != ProjectStatus.Cancelled
            && !project.IsPaused;

    /// <summary>Compiled once for the process: the per-row read runs for every row of every page, so compiling
    /// the tree per call would make a projection pay for the sharing.</summary>
    private static readonly Func<Project, DateTimeOffset, bool> DelayedRuleCompiled = DelayedRule.Compile();

    /// <summary>Whether this project is delayed at the supplied instant. Computed at read time from the caller's
    /// clock, never stored.</summary>
    public bool IsDelayed(DateTimeOffset nowUtc) => DelayedRuleCompiled(this, nowUtc);

    /// <summary>
    /// The same rule as a query predicate, with the instant baked in — what a repository hands to the database to
    /// count delayed projects in one aggregate rather than loading them to ask each in turn.
    /// <para>
    /// The instant is substituted into the shared tree rather than the tree being rewritten around it, so the
    /// predicate the database evaluates is the predicate <see cref="IsDelayed"/> evaluates, by construction.
    /// </para>
    /// </summary>
    public static Expression<Func<Project, bool>> DelayedAsOf(DateTimeOffset nowUtc)
    {
        var project = DelayedRule.Parameters[0];
        var body = new InstantSubstitution(DelayedRule.Parameters[1], nowUtc).Visit(DelayedRule.Body);
        return Expression.Lambda<Func<Project, bool>>(body, project);
    }

    /// <summary>Replaces the rule's <c>nowUtc</c> parameter with a constant, leaving a single-parameter predicate
    /// a query provider can translate. An <c>Invoke</c> of the two-parameter lambda would be simpler to write and
    /// is not reliably translatable.</summary>
    private sealed class InstantSubstitution(ParameterExpression instant, DateTimeOffset value) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) =>
            node == instant ? Expression.Constant(value, typeof(DateTimeOffset)) : base.VisitParameter(node);
    }

    private void Require(ProjectStatus required, string verb)
    {
        if (Status != required)
        {
            throw new BusinessRuleViolationException($"Cannot {verb} a project in {Status.Name} status.");
        }
    }

    private void RequireNotPaused(string verb)
    {
        if (IsPaused)
        {
            throw new BusinessRuleViolationException($"Cannot {verb} a paused project — resume it first.");
        }
    }

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
