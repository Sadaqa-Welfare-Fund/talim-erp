using System.Linq.Expressions;
using Ardalis.GuardClauses;
using Talim.Erp.SharedKernel.Common;
using Talim.Erp.SharedKernel.Exceptions;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Domain.Common;
using Talim.Erp.Srm.Domain.Common.Tags;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Domain.Partners.Events;
using Talim.Erp.Srm.Domain.Partners.ValueObjects;

namespace Talim.Erp.Srm.Domain.Partners.Aggregates;

/// <summary>
/// Partner organization — the central anchor of the SRM domain. Beyond a directory record it carries the
/// risk profile, per-program recommendation and the approval gate for new projects. Audit columns are
/// stamped centrally by the SharedKernel interceptor; domain code never writes them.
/// </summary>
public sealed class Partner : AuditableEntity, IAggregateRoot
{
    /// <summary>Bounds the <see cref="Website"/> column. Unlike the email, phone and address fields, a website
    /// has no value object of its own to carry its bound, so it lives on the aggregate — the same place a
    /// catalogue name's maximum lives. The configuration and the validators read it.</summary>
    public const int MaxWebsiteLength = 300;

    private readonly List<PartnerCountry> _countries = new();
    private readonly List<PartnerProgramArea> _programAreas = new();
    private readonly List<PartnerRedFlag> _redFlags = new();
    private readonly List<BankAccount> _bankAccounts = new();
    private readonly List<PartnerTag> _tags = new();

    private Partner()
    {
    }

    private Partner(string name, Guid partnerTypeId, PartnerStatus status)
    {
        Id = Guid.NewGuid();
        Name = name;
        PartnerTypeId = partnerTypeId;
        Status = status;
        RiskLevel = RiskLevel.Unassessed;
        DueDiligenceStatus = DueDiligenceStatus.NotStarted;
        MouSigned = false;
        ApprovedForNewProjects = false;
    }

    public string Name { get; private set; } = string.Empty;
    public string? Website { get; private set; }
    public EmailAddress Email { get; private set; } = null!;
    public PhoneNumber? Phone { get; private set; }
    public Address? Address { get; private set; }

    // PartnerType is referenced by id (FK to the PartnerTypes catalogue), required.
    public Guid PartnerTypeId { get; private set; }
    public PartnerStatus Status { get; private set; } = PartnerStatus.Draft;

    /// <summary>Bounds <see cref="AssessmentScore"/>, which is a mean of ratings on the ratings' own 1–5 scale
    /// and therefore lands inside it. Declared here because this aggregate owns the column.</summary>
    public const decimal MinAssessmentScore = 1m;

    /// <inheritdoc cref="MinAssessmentScore"/>
    public const decimal MaxAssessmentScore = 5m;

    /// <summary>
    /// The partner's overall assessment score — the mean of its per-criterion means, stored so a list of
    /// partners can be ordered by it without computing it per row. <c>null</c> means the partner has no live
    /// ratings, never that it scored zero.
    /// <para>
    /// Derived, not entered. It is recomputed by the domain-event handlers for a rating being recorded or
    /// retracted, in the same transaction as that write, so it cannot disagree with the ratings it summarises.
    /// The single-partner read at <c>GET /api/partners/{id}/assessment-score</c> still computes from the
    /// ratings rather than reading this, which is what keeps the two independently checkable.
    /// </para>
    /// </summary>
    public decimal? AssessmentScore { get; private set; }

    /// <summary>
    /// Derived, never entered. Always equals <see cref="Enums.RiskLevel.ForScore"/> of
    /// <see cref="AssessmentScore"/>, because <see cref="SetAssessmentScore"/> is the only writer of either and
    /// moves them together. A partner nobody has rated is <c>Unassessed</c> — not <c>Low</c>, which is a
    /// judgement in the partner's favour that nobody made.
    /// </summary>
    public RiskLevel RiskLevel { get; private set; } = RiskLevel.Unassessed;
    public DueDiligenceStatus DueDiligenceStatus { get; private set; } = DueDiligenceStatus.NotStarted;

    /// <summary>When and by whom <see cref="DueDiligenceStatus"/> last moved — the same who/when pair MoU and
    /// approval carry. Null until the first real change; partners that moved before this column existed stay null.</summary>
    public DateTimeOffset? DueDiligenceChangedOnUtc { get; private set; }
    public Guid? DueDiligenceChangedByUserId { get; private set; }

    public bool MouSigned { get; private set; }
    public DateTimeOffset? MouSignedOnUtc { get; private set; }
    public Guid? MouSignedByUserId { get; private set; }

    public bool ApprovedForNewProjects { get; private set; }

    /// <summary>
    /// The usability gate: a partner may be put on a new project only when it is <c>Active</c> AND approved for
    /// new projects. The two are independent axes (approval is not conditioned on status, nor status on approval),
    /// so neither alone is enough — a Draft partner can already be approved, and an Active one can have its
    /// approval revoked.
    /// <para>
    /// One rule, two readers: a repository hands this tree to the database, and
    /// <see cref="IsAssignableToNewProjects"/> compiles it for an in-memory check, so the predicate the query
    /// evaluates is the predicate the aggregate answers with, by construction.
    /// </para>
    /// </summary>
    public static readonly Expression<Func<Partner, bool>> AssignableToNewProjects =
        p => p.Status == PartnerStatus.Active && p.ApprovedForNewProjects;

    private static readonly Func<Partner, bool> AssignableToNewProjectsCompiled = AssignableToNewProjects.Compile();

    /// <summary>Whether this partner may be put on a new project — see <see cref="AssignableToNewProjects"/>.
    /// A method rather than a property so EF never mistakes it for a column.</summary>
    public bool IsAssignableToNewProjects() => AssignableToNewProjectsCompiled(this);

    public DateTimeOffset? ApprovedOnUtc { get; private set; }
    public Guid? ApprovedByUserId { get; private set; }
    public string? ApprovalReason { get; private set; }

    public string? RecommendationSummary { get; private set; }

    public IReadOnlyCollection<PartnerCountry> Countries => _countries;
    public IReadOnlyCollection<PartnerProgramArea> ProgramAreas => _programAreas;
    public IReadOnlyCollection<PartnerRedFlag> RedFlags => _redFlags;

    // Tags twice, as on TaskItem: the navigation is what a list predicate translates to SQL; the id projection
    // is what the mapper and the write-path check read in memory.
    public IReadOnlyCollection<PartnerTag> Tags => _tags;
    public IReadOnlyCollection<Guid> TagIds => _tags.Select(t => t.TagId).ToList();

    // Catalogue references by id (reference-by-id via link entities); Partner never navigates the aggregates.
    public IReadOnlyCollection<Guid> CountryIds => _countries.Select(c => c.CountryId).ToList();

    // No LanguageIds, and the absence is the rule rather than an omission: a partner does not speak a
    // language, its people do. Its languages are the distinct union of what its linked, active contacts
    // speak — derived when read, stored nowhere, and settable by nothing. Deriving is what removes the five
    // write paths a maintained copy would need, one of which (a contact moving between partners) touches two
    // partners at once. See `partner-spoken-languages`.

    // Program areas carry two different statements. What the partner says it does:
    public IReadOnlyCollection<Guid> ServedProgramAreaIds =>
        _programAreas.Where(pa => pa.Role == ProgramAreaRole.Serves).Select(pa => pa.ProgramAreaId).ToList();

    // …and what we make of them for it, which is nobody's claim but ours:
    public IReadOnlyCollection<ProgramAreaAssignment> ProgramAreaJudgements =>
        _programAreas.Where(pa => pa.Role != ProgramAreaRole.Serves)
            .Select(pa => ProgramAreaAssignment.Create(pa.ProgramAreaId, pa.Role))
            .ToList();
    public IReadOnlyCollection<Guid> RedFlagIds => _redFlags.Select(f => f.RedFlagId).ToList();
    public IReadOnlyCollection<BankAccount> BankAccounts => _bankAccounts.AsReadOnly();

    /// <summary>
    /// Creates a new partner in Draft status from its required core — the name, the type and the email — so the
    /// aggregate is valid the moment it exists. Everything else, the phone and the address included, is
    /// optional and is applied afterwards through the focused setters an update uses. A partner is recorded
    /// before anyone has done due diligence on it; demanding an address at that moment asks for a fabrication.
    /// </summary>
    public static Partner Create(
        string name,
        DateTimeOffset nowUtc,
        Guid partnerTypeId,
        EmailAddress email,
        PhoneNumber? phone,
        Address? address,
        PartnerStatus? initialStatus = null)
    {
        Guard.Against.NullOrWhiteSpace(name);
        Guard.Against.Default(partnerTypeId);
        Guard.Against.Null(email);

        var status = initialStatus ?? PartnerStatus.Draft;
        if (status != PartnerStatus.Draft && status != PartnerStatus.Active)
        {
            throw new BusinessRuleViolationException(
                $"A partner cannot be created with {status.Name} status; only Draft or Active.");
        }

        var partner = new Partner(name.Trim(), partnerTypeId, status)
        {
            Email = email,
            Phone = phone,
            Address = address,
        };

        partner.RegisterDomainEvent(new PartnerCreatedDomainEvent(partner.Id, partner.Name, nowUtc));
        return partner;
    }

    public void Rename(string name)
    {
        Guard.Against.NullOrWhiteSpace(name);
        Name = name.Trim();
    }

    /// <summary>
    /// Replaces the contact details — a focused, full-replace setter owning one slice of the editable profile.
    /// Only the email is required; the phone and the address may be cleared, and clearing them is how a partner
    /// goes back to having recorded neither.
    /// </summary>
    public void SetContactDetails(EmailAddress email, PhoneNumber? phone, Address? address, string? website)
    {
        Guard.Against.Null(email);

        Email = email;
        Phone = phone;
        Address = address;
        Website = string.IsNullOrWhiteSpace(website) ? null : website.Trim();
    }

    /// <summary>Replaces the partner's type — a fact about the partner, and part of its profile.</summary>
    public void SetPartnerType(Guid partnerTypeId)
    {
        Guard.Against.Default(partnerTypeId);
        PartnerTypeId = partnerTypeId;
    }

    /// <summary>
    /// Replaces the stored assessment score, and with it the derived risk level. Written only by the
    /// domain-event handlers that react to a rating being recorded or retracted, inside the same transaction as
    /// that write — never by a user-facing command.
    /// <para>
    /// <c>null</c> means nobody has rated this partner, and is not the same as a low score: zero is not even in
    /// the 1–5 range the ratings use. Do not default it.
    /// </para>
    /// <para>
    /// <strong>The risk level moves here and nowhere else.</strong> Deriving it inside this setter rather than
    /// in a second handler on the same event is what makes drift structurally impossible: there is no code path
    /// that can move the score and leave the risk behind. A sibling handler would only make drift unlikely.
    /// </para>
    /// <para>
    /// Distinct from <see cref="SetAssessment"/> despite the name — that one replaces the recommendation
    /// summary and the red flags a human writes. This is the number computed from the partner's ratings.
    /// </para>
    /// </summary>
    public void SetAssessmentScore(decimal? assessmentScore, DateTimeOffset nowUtc)
    {
        if (assessmentScore is { } score)
        {
            Guard.Against.OutOfRange(score, nameof(assessmentScore), MinAssessmentScore, MaxAssessmentScore);
        }

        AssessmentScore = assessmentScore;

        var derived = RiskLevel.ForScore(assessmentScore);
        if (derived == RiskLevel)
        {
            // Same band. A score moving from 4.10 to 4.30 is not a risk transition, and a log row for it
            // would be noise in the one feed a compliance reader consults for decisions.
            return;
        }

        var previous = RiskLevel;
        RiskLevel = derived;
        RegisterDomainEvent(
            new PartnerRiskLevelChangedDomainEvent(Id, previous, derived, assessmentScore, nowUtc));
    }

    /// <summary>Replaces the recommendation summary and the red-flag references in full; supplied ids become
    /// the complete set.</summary>
    public void SetAssessment(string? recommendationSummary, IEnumerable<Guid>? redFlagIds)
    {
        RecommendationSummary = string.IsNullOrWhiteSpace(recommendationSummary)
            ? null
            : recommendationSummary.Trim();

        _redFlags.Clear();
        foreach (var id in Distinct(redFlagIds))
        {
            _redFlags.Add(new PartnerRedFlag(id));
        }
    }

    /// <summary>Replaces the tag references in full — passing nothing clears them — as a diff through
    /// <see cref="TagLinks.Replace"/>: tags the partner already carries keep their link. Part of the profile: a
    /// tag-only edit is recorded by <see cref="RecordProfileUpdated"/> as <c>Tags</c>.</summary>
    public void SetTags(IEnumerable<Guid>? tagIds) => TagLinks.Replace(_tags, tagIds, id => new PartnerTag(id));

    /// <summary>Replaces the country references in full; supplied ids become the complete set.</summary>
    public void SetCountries(IEnumerable<Guid>? countryIds)
    {
        _countries.Clear();
        foreach (var id in Distinct(countryIds))
        {
            _countries.Add(new PartnerCountry(id));
        }
    }

    /// <summary>
    /// Replaces the areas the partner claims to work in; the supplied ids become the complete set. Clears only
    /// the <c>Serves</c> rows — the judgements are a separate statement, made by someone else, and survive.
    /// </summary>
    public void SetServedProgramAreas(IEnumerable<Guid>? programAreaIds)
    {
        _programAreas.RemoveAll(pa => pa.Role == ProgramAreaRole.Serves);
        foreach (var id in Distinct(programAreaIds))
        {
            _programAreas.Add(new PartnerProgramArea(id, ProgramAreaRole.Serves));
        }
    }

    /// <summary>
    /// Replaces our judgement of the partner per program area — whether we recommend, caution against, or avoid
    /// them for it. Clears only the judgement rows, leaving the partner's own <c>Serves</c> claim untouched:
    /// a partner saying it delivers an area is not the same statement as us trusting it there.
    /// De-duplicates by the (id, role) pair; contradictory judgements on one area are allowed by design.
    /// </summary>
    public void SetProgramAreaJudgements(IEnumerable<ProgramAreaAssignment>? judgements)
    {
        _programAreas.RemoveAll(pa => pa.Role != ProgramAreaRole.Serves);
        if (judgements is null)
        {
            return;
        }

        var seen = new HashSet<(Guid, ProgramAreaRole)>();
        foreach (var judgement in judgements)
        {
            // A judgement is not a claim. The command validator rejects this first (a 400); this guard is the
            // backstop that keeps the invariant true for any caller that skips the pipeline.
            if (judgement.Role == ProgramAreaRole.Serves)
            {
                throw new BusinessRuleViolationException(
                    "Serves is the partner's own claim, not a judgement; set it through the served program areas.");
            }

            if (seen.Add((judgement.ProgramAreaId, judgement.Role)))
            {
                _programAreas.Add(new PartnerProgramArea(judgement.ProgramAreaId, judgement.Role));
            }
        }
    }

    /// <summary>Replaces the bank accounts in full, re-enforcing the "one official account" invariant.</summary>
    public void ReplaceBankAccounts(IEnumerable<BankAccount>? accounts)
    {
        _bankAccounts.Clear();
        if (accounts is null)
        {
            return;
        }

        foreach (var account in accounts)
        {
            AddBankAccount(account);
        }
    }

    /// <summary>
    /// Records that the profile was edited, naming the fields detection saw move.
    /// <para>
    /// Separate from the setters above and called after them, because "what changed" is only knowable once
    /// they have all run — a full replace calls every setter unconditionally, so no single one of them can
    /// tell. It excludes nothing: none of the profile setters raises an event of its own, so nothing here is
    /// already recorded elsewhere.
    /// </para>
    /// </summary>
    public void RecordProfileUpdated(DateTimeOffset nowUtc, IReadOnlyCollection<string> detectedFields)
    {
        if (UpdatedFields.Report(detectedFields, ProfileFieldsRecordedByTheirOwnEvent) is not { } fields)
        {
            return;
        }

        RegisterDomainEvent(new PartnerProfileUpdatedDomainEvent(Id, fields.Names, nowUtc));
    }

    /// <summary>
    /// Records that the compliance data was edited, naming the fields detection saw move — minus the ones that
    /// already announce themselves. Distinct from <see cref="RecordProfileUpdated"/> because it is a distinct
    /// act reached through a distinct command.
    /// </summary>
    public void RecordComplianceUpdated(DateTimeOffset nowUtc, IReadOnlyCollection<string> detectedFields)
    {
        if (UpdatedFields.Report(detectedFields, ComplianceFieldsRecordedByTheirOwnEvent) is not { } fields)
        {
            return;
        }

        RegisterDomainEvent(new PartnerComplianceUpdatedDomainEvent(Id, fields.Names, nowUtc));
    }

    /// <summary>The profile edit excludes nothing — <see cref="Rename"/>, <see cref="SetContactDetails"/>,
    /// <see cref="SetPartnerType"/>, <see cref="SetCountries"/>, <see cref="SetServedProgramAreas"/> and
    /// <see cref="ReplaceBankAccounts"/> raise no events, so nothing it touches is recorded twice.</summary>
    private static readonly IReadOnlySet<string> ProfileFieldsRecordedByTheirOwnEvent =
        new HashSet<string>(StringComparer.Ordinal);

    /// <summary><see cref="SetDueDiligenceStatus"/> raises <c>PartnerDueDiligenceChangedDomainEvent</c> and
    /// appends its own <c>DueDiligenceChanged</c> row, so a compliance edit that moved only the status is
    /// already recorded and must not produce a second line beside it.
    /// <para>
    /// The tell for growing this list: every setter on this aggregate that takes a <c>nowUtc</c> is a setter
    /// that raises an event. A new one arriving here without its name being added is the drift this list
    /// exists to prevent.
    /// </para></summary>
    private static readonly IReadOnlySet<string> ComplianceFieldsRecordedByTheirOwnEvent =
        new HashSet<string>(StringComparer.Ordinal)
        {
            nameof(DueDiligenceStatus), nameof(DueDiligenceChangedOnUtc), nameof(DueDiligenceChangedByUserId),
        };

    /// <summary>
    /// Approval, MoU and due-diligence are auditable transitions: each records who/when
    /// (actor null until the User mirror resolves the current user) and raises a domain event.
    /// Not settable through create or update — these methods are the only surface.
    /// Moves the due-diligence status. Restating the current status is a no-op: the compliance surface is
    /// full-replace, so it re-sends the status on every save, and the event announces a change — firing it for
    /// a save that moved nothing would make its name a lie.
    /// </summary>
    public void SetDueDiligenceStatus(DueDiligenceStatus status, DateTimeOffset nowUtc, Guid? byUserId)
    {
        Guard.Against.Null(status);
        if (DueDiligenceStatus == status)
        {
            return;
        }

        DueDiligenceStatus = status;
        DueDiligenceChangedOnUtc = nowUtc;
        DueDiligenceChangedByUserId = byUserId;
        RegisterDomainEvent(new PartnerDueDiligenceChangedDomainEvent(Id, status.Name, nowUtc));
    }

    public void SignMou(DateTimeOffset nowUtc, Guid? byUserId)
    {
        MouSigned = true;
        MouSignedOnUtc = nowUtc;
        MouSignedByUserId = byUserId;
        RegisterDomainEvent(new PartnerMouSignedDomainEvent(Id, byUserId, nowUtc));
    }

    public void ApproveForNewProjects(DateTimeOffset nowUtc, Guid? byUserId, string? reason)
    {
        ApprovedForNewProjects = true;
        ApprovedOnUtc = nowUtc;
        ApprovedByUserId = byUserId;
        ApprovalReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        RegisterDomainEvent(new PartnerApprovedForNewProjectsDomainEvent(Id, byUserId, nowUtc));
    }

    public void RevokeApprovalForNewProjects(DateTimeOffset nowUtc, Guid? byUserId, string? reason)
    {
        ApprovedForNewProjects = false;
        ApprovedOnUtc = nowUtc;
        ApprovedByUserId = byUserId;
        ApprovalReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        RegisterDomainEvent(new PartnerApprovalRevokedDomainEvent(Id, byUserId, nowUtc));
    }

    /// <summary>
    /// Guarded transitions — the state machine is enforced here so no caller can
    /// bypass it. A partner is born Draft (constructor); status changes only
    /// through these methods, never via create/update. An illegal transition is a
    /// business-rule violation (mapped to a 400 by the Mediator pipeline). Each
    /// transition raises a same-module domain event carrying the partner id and the
    /// supplied timestamp (the domain reads no clock — the handler passes nowUtc),
    /// mirroring the compliance transitions above. The event fires only after the
    /// guard passes and the state changes, so a rejected move announces nothing.
    ///   Activate : Draft | Suspended -> Active     -> PartnerActivatedDomainEvent
    ///   Suspend  : Active -> Suspended              -> PartnerSuspendedDomainEvent
    ///   Archive  : Draft | Active | Suspended -> Archived -> PartnerArchivedDomainEvent
    ///   Restore  : Archived -> Active              -> PartnerRestoredDomainEvent
    /// </summary>
    public void Activate(DateTimeOffset nowUtc)
    {
        if (Status != PartnerStatus.Draft && Status != PartnerStatus.Suspended)
        {
            throw new BusinessRuleViolationException($"Cannot activate a partner in {Status.Name} status.");
        }

        Status = PartnerStatus.Active;
        RegisterDomainEvent(new PartnerActivatedDomainEvent(Id, nowUtc));
    }

    public void Suspend(DateTimeOffset nowUtc)
    {
        if (Status != PartnerStatus.Active)
        {
            throw new BusinessRuleViolationException($"Cannot suspend a partner in {Status.Name} status.");
        }

        Status = PartnerStatus.Suspended;
        RegisterDomainEvent(new PartnerSuspendedDomainEvent(Id, nowUtc));
    }

    public void Archive(DateTimeOffset nowUtc)
    {
        if (Status == PartnerStatus.Archived)
        {
            throw new BusinessRuleViolationException("Partner is already archived.");
        }

        Status = PartnerStatus.Archived;
        RegisterDomainEvent(new PartnerArchivedDomainEvent(Id, nowUtc));
    }

    public void Restore(DateTimeOffset nowUtc)
    {
        if (Status != PartnerStatus.Archived)
        {
            throw new BusinessRuleViolationException($"Cannot restore a partner in {Status.Name} status.");
        }

        Status = PartnerStatus.Active;
        RegisterDomainEvent(new PartnerRestoredDomainEvent(Id, nowUtc));
    }

    /// <summary>
    /// Adds a bank account. Enforces the "one official account" invariant: marking the new account official
    /// clears the flag on any existing official account, so at most one remains official.
    /// </summary>
    public void AddBankAccount(BankAccount account)
    {
        Guard.Against.Null(account);

        if (account.IsOfficial)
        {
            DemoteOfficialAccounts();
        }

        _bankAccounts.Add(account);
    }

    private void DemoteOfficialAccounts()
    {
        for (var i = 0; i < _bankAccounts.Count; i++)
        {
            if (_bankAccounts[i].IsOfficial)
            {
                _bankAccounts[i] = _bankAccounts[i].WithOfficial(false);
            }
        }
    }


    private static IEnumerable<Guid> Distinct(IEnumerable<Guid>? ids) =>
        ids is null ? [] : ids.Where(id => id != Guid.Empty).Distinct();
}
