using System.Linq.Expressions;
using Ardalis.GuardClauses;
using Talim.Erp.SharedKernel.Common;
using Talim.Erp.SharedKernel.Exceptions;
using Talim.Erp.Srm.Domain.Campaigns.Enums;
using Talim.Erp.Srm.Domain.Common;
using Talim.Erp.Srm.Domain.Common.Tags;
using Talim.Erp.Srm.Domain.Campaigns.Events;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;

namespace Talim.Erp.Srm.Domain.Campaigns.Aggregates;

/// <summary>
/// A time-boxed initiative of a given type — the third aggregate of the SRM domain, and the umbrella future
/// Projects will hang under (1:N via <c>Project.CampaignId</c>; Projects do not exist yet, and the campaign
/// deliberately holds no collection of them). The type is referenced by id (a scalar FK to the CampaignTypes
/// catalogue); the campaign never navigates into that aggregate. Audit columns are stamped centrally by the
/// SharedKernel interceptor; domain code never writes them.
/// </summary>
public sealed class Campaign : AuditableEntity, IAggregateRoot
{
    private readonly List<CampaignTag> _tags = new();

    private Campaign()
    {
    }

    private Campaign(string name, Guid campaignTypeId, CampaignPeriod period, CampaignStatus status)
    {
        Id = Guid.NewGuid();
        Name = name;
        CampaignTypeId = campaignTypeId;
        Period = period;
        Status = status;
    }

    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }

    // The type is referenced by id (FK to the CampaignTypes catalogue), required. A scalar rather than a link
    // entity: a campaign has exactly one type, which is PartnerTypeId's shape.
    public Guid CampaignTypeId { get; private set; }

    public CampaignPeriod Period { get; private set; } = null!;

    public CampaignStatus Status { get; private set; } = CampaignStatus.Draft;

    /// <summary>The staff member responsible for the campaign. A bare <see cref="Guid"/> with no foreign key and
    /// no existence check: the Identity module is not built yet, so there is nothing to validate against.
    /// Optional today; the intent is to make it required once users exist, which will revise this whole area.</summary>
    public Guid? ManagerUserId { get; private set; }

    // The navigation for the list filter, the projection for mappers and the write-path check of which tags the
    // campaign already holds. The campaign's one child collection: anything loading it for a write must include it.
    public IReadOnlyCollection<CampaignTag> Tags => _tags;
    public IReadOnlyCollection<Guid> TagIds => _tags.Select(t => t.TagId).ToList();

    /// <summary>
    /// Creates a campaign from its required core, so the aggregate is valid the moment it exists. The optional
    /// attributes — description, manager — are applied afterwards through their focused setters, the same ones
    /// an update uses.
    /// <para>
    /// <paramref name="initialStatus"/> is restricted to Draft or Active: a campaign is either still being
    /// drafted or already running at birth. Planned, Completed and Archived are reached only through the guarded
    /// transitions, never set at create. Mirrors the partner's birth-status rule.
    /// </para>
    /// </summary>
    public static Campaign Create(
        string name,
        DateTimeOffset nowUtc,
        Guid campaignTypeId,
        CampaignPeriod period,
        CampaignStatus? initialStatus = null)
    {
        Guard.Against.NullOrWhiteSpace(name);
        Guard.Against.Default(campaignTypeId);
        Guard.Against.Null(period);

        var status = initialStatus ?? CampaignStatus.Draft;
        if (status != CampaignStatus.Draft && status != CampaignStatus.Active)
        {
            throw new BusinessRuleViolationException(
                $"A campaign cannot be created with {status.Name} status; only Draft or Active.");
        }

        var campaign = new Campaign(name.Trim(), campaignTypeId, period, status);

        campaign.RegisterDomainEvent(new CampaignCreatedDomainEvent(campaign.Id, campaign.Name, nowUtc));
        return campaign;
    }

    public void Rename(string name)
    {
        Guard.Against.NullOrWhiteSpace(name);
        Name = name.Trim();
    }

    public void SetDescription(string? description) =>
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();

    public void SetType(Guid campaignTypeId)
    {
        Guard.Against.Default(campaignTypeId);
        CampaignTypeId = campaignTypeId;
    }

    public void SetPeriod(CampaignPeriod period)
    {
        Guard.Against.Null(period);
        Period = period;
    }

    /// <summary>Replaces the tag references in full — diffed, so a tag the campaign keeps keeps its link row.
    /// Whether each id exists, and whether a retired one may be added, is the handlers' check.</summary>
    public void SetTags(IEnumerable<Guid>? tagIds) => TagLinks.Replace(_tags, tagIds, id => new CampaignTag(id));

    /// <summary>Sets (or clears) the responsible manager. Existence is the handlers' concern — every create
    /// and update path verifies the id names an active user through the cross-module <c>IUserDirectory</c>
    /// seam before this runs. A genuine assignment to a real user announces itself; clearing, keeping the
    /// same manager, or an empty Guid (not a reference — the same rule the task owner ids follow) raise
    /// nothing: there is no "unassigned" notice anywhere in this system.</summary>
    public void SetManager(Guid? managerUserId, DateTimeOffset nowUtc)
    {
        var previousManagerUserId = ManagerUserId;
        ManagerUserId = managerUserId;

        if (managerUserId is { } newManager && newManager != Guid.Empty && newManager != previousManagerUserId)
        {
            RegisterDomainEvent(new CampaignManagerAssignedDomainEvent(
                Id, nowUtc, previousManagerUserId, newManager, Name));
        }
    }

    /// <summary>
    /// Records that the campaign was edited, naming the fields detection saw move — minus the ones that already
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

        RegisterDomainEvent(new CampaignUpdatedDomainEvent(Id, fields.Names, nowUtc));
    }

    /// <summary><see cref="SetManager"/> raises <c>CampaignManagerAssignedDomainEvent</c> and appends its own
    /// row, so an edit that moved only the manager is already recorded and must not add a redundant line beside
    /// it.
    /// <para>
    /// The tell for growing this list: every setter on this aggregate that takes a <c>nowUtc</c> is a setter
    /// that raises an event.
    /// </para></summary>
    private static readonly IReadOnlySet<string> FieldsRecordedByTheirOwnEvent =
        new HashSet<string>(StringComparer.Ordinal) { nameof(ManagerUserId) };

    /// <summary>
    /// Guarded transitions — the state machine is enforced here so no caller can bypass it. A campaign is born
    /// Draft or Active (factory); status changes only through these methods, never via create/update. An
    /// illegal transition is a business-rule violation (mapped to a 400 by the Mediator pipeline). Each
    /// transition raises a same-module domain event carrying the campaign id and the supplied timestamp (the
    /// domain reads no clock — the handler passes nowUtc), mirroring Partner. The event fires only after the
    /// guard passes and the state changes, so a rejected move announces nothing.
    ///   Plan     : Draft -> Planned                        -> CampaignPlannedDomainEvent
    ///   Activate : Draft | Planned -> Active               -> CampaignActivatedDomainEvent
    ///   Complete : Active -> Completed                     -> CampaignCompletedDomainEvent
    ///   Reopen   : Completed -> Active                     -> CampaignReopenedDomainEvent
    ///   Archive  : (any state != Archived) -> Archived     -> CampaignArchivedDomainEvent  (unconditional — see below)
    ///   Restore  : Archived -> Active                      -> CampaignRestoredDomainEvent
    /// </summary>
    public void Plan(DateTimeOffset nowUtc)
    {
        if (Status != CampaignStatus.Draft)
        {
            throw new BusinessRuleViolationException($"Cannot plan a campaign in {Status.Name} status.");
        }

        Status = CampaignStatus.Planned;
        RegisterDomainEvent(new CampaignPlannedDomainEvent(Id, nowUtc));
    }

    public void Activate(DateTimeOffset nowUtc)
    {
        if (Status != CampaignStatus.Draft && Status != CampaignStatus.Planned)
        {
            throw new BusinessRuleViolationException($"Cannot activate a campaign in {Status.Name} status.");
        }

        Status = CampaignStatus.Active;
        RegisterDomainEvent(new CampaignActivatedDomainEvent(Id, nowUtc));
    }

    public void Complete(DateTimeOffset nowUtc)
    {
        if (Status != CampaignStatus.Active)
        {
            throw new BusinessRuleViolationException($"Cannot complete a campaign in {Status.Name} status.");
        }

        Status = CampaignStatus.Completed;
        RegisterDomainEvent(new CampaignCompletedDomainEvent(Id, nowUtc));
    }

    public void Reopen(DateTimeOffset nowUtc)
    {
        if (Status != CampaignStatus.Completed)
        {
            throw new BusinessRuleViolationException($"Cannot reopen a campaign in {Status.Name} status.");
        }

        Status = CampaignStatus.Active;
        RegisterDomainEvent(new CampaignReopenedDomainEvent(Id, nowUtc));
    }

    /// <summary>
    /// Archives the campaign. Deliberately unconditional beyond "not already archived": archiving is a pure
    /// visibility act with no relationship to the campaign's (future) projects. Should a rule ever couple the
    /// two — "cannot archive with an open project" — it is added additively here as an
    /// <c>Archive(nowUtc, hasOpenProjects)</c> overload that receives the fact, exactly the manoeuvre the
    /// <c>nowUtc</c> parameter already uses; nothing about the current signature forecloses it.
    /// </summary>
    public void Archive(DateTimeOffset nowUtc)
    {
        if (Status == CampaignStatus.Archived)
        {
            throw new BusinessRuleViolationException("Campaign is already archived.");
        }

        Status = CampaignStatus.Archived;
        RegisterDomainEvent(new CampaignArchivedDomainEvent(Id, nowUtc));
    }

    public void Restore(DateTimeOffset nowUtc)
    {
        if (Status != CampaignStatus.Archived)
        {
            throw new BusinessRuleViolationException($"Cannot restore a campaign in {Status.Name} status.");
        }

        Status = CampaignStatus.Active;
        RegisterDomainEvent(new CampaignRestoredDomainEvent(Id, nowUtc));
    }

    /// <summary>
    /// Delay is derived, never stored: an end date that has passed while the campaign is not yet terminal
    /// (Completed/Archived). Pre-active statuses (Draft/Planned) can be delayed — the dashboard counts them on the
    /// same terminal set. Campaign has no pause, so unlike <c>Project</c> nothing freezes the clock.
    /// <para>
    /// This is the single definition of that rule, written as an expression tree so the two readers that need it
    /// share it: <see cref="IsDelayed"/> evaluates it per row, and <see cref="DelayedAsOf"/> hands it to the
    /// database. Same shape as <c>Project.DelayedRule</c>.
    /// </para>
    /// </summary>
    private static readonly Expression<Func<Campaign, DateTimeOffset, bool>> DelayedRule =
        (campaign, nowUtc) =>
            campaign.Period.EndDate < nowUtc
            && campaign.Status != CampaignStatus.Completed
            && campaign.Status != CampaignStatus.Archived;

    /// <summary>Compiled once for the process, so a per-row read does not pay for the sharing.</summary>
    private static readonly Func<Campaign, DateTimeOffset, bool> DelayedRuleCompiled = DelayedRule.Compile();

    /// <summary>Whether this campaign is delayed at the supplied instant. Computed at read time from the caller's
    /// clock, never stored.</summary>
    public bool IsDelayed(DateTimeOffset nowUtc) => DelayedRuleCompiled(this, nowUtc);

    /// <summary>
    /// The same rule as a query predicate, with the instant baked in — what a repository hands to the database to
    /// count delayed campaigns in one aggregate. The instant is substituted into the shared tree, so the predicate
    /// the database evaluates is the predicate <see cref="IsDelayed"/> evaluates, by construction.
    /// </summary>
    public static Expression<Func<Campaign, bool>> DelayedAsOf(DateTimeOffset nowUtc)
    {
        var campaign = DelayedRule.Parameters[0];
        var body = new InstantSubstitution(DelayedRule.Parameters[1], nowUtc).Visit(DelayedRule.Body);
        return Expression.Lambda<Func<Campaign, bool>>(body, campaign);
    }

    /// <summary>Replaces the rule's <c>nowUtc</c> parameter with a constant, leaving a single-parameter predicate
    /// a query provider can translate.</summary>
    private sealed class InstantSubstitution(ParameterExpression instant, DateTimeOffset value) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) =>
            node == instant ? Expression.Constant(value, typeof(DateTimeOffset)) : base.VisitParameter(node);
    }
}
