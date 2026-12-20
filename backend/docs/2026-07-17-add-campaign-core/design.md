## Context

This records the decisions the Campaign design converged on across discovery — the ones a reader would otherwise
reverse-engineer, and the two that were argued both ways before landing (the state machine's shape, and archive's
relationship to projects). Campaign is the third SRM aggregate; it follows Partner and Contact closely, so most
of the design is "the same as those, for the same reasons." What follows is only what is Campaign-specific or
was a genuine choice.

## Decisions

### D1 — Type is a catalogue, status is a `SmartEnum`

The classification rule (`add-red-flag-catalogue` D1): *does anything read it and decide?*

```
CampaignType    → an extensible label. Fundraising, Emergency Relief. Nothing branches on it.  → DATABASE (add-campaign-type-catalogue)
CampaignStatus  → a state machine. Draft|Planned|Active|Completed|Archived, guarded moves.       → SMARTENUM
```

Same split as PartnerType (DB) vs PartnerStatus (SmartEnum). The type is referenced by id — a scalar FK, because
a campaign has exactly one type (the `PartnerTypeId`/`Contact.CountryId` shape, not a link table).

### D2 — Status is a single guarded machine, Partner-style — including Archived

Two models were on the table. **Merge** (Archived is one of the status values, all guarded) versus **two axes**
(progress states as a `SmartEnum` + archive as a separate `ISoftDelete`/`IsArchived` flag). The two-axis model is
strictly more D4-correct — progress and visibility are independent statements, and merging them is the very trap
D4 names. The merge model was chosen anyway, deliberately, for **consistency with the house**: Partner already
treats Archived as a guarded status value, and a third aggregate that invents a second pattern for the same idea
costs more in surprise than the D4 impurity costs in correctness. One pattern, uniformly applied, beats a purer
pattern applied once.

```
CampaignStatus : SmartEnum, persisted by name (never ordinal)
  Draft(1)  Planned(2)  Active(3)  Completed(4)  Archived(5)

guarded transitions (each throws BusinessRuleViolationException on an illegal move):
  Plan()     : Draft → Planned
  Activate() : Draft | Planned → Active          ← Draft → Active direct is legal (skips Planned)
  Complete() : Active → Completed
  Reopen()   : Completed → Active                ← reopening a completed campaign is allowed
  Archive()  : (≠ Archived) → Archived           ← unconditional; see D3
  Restore()  : Archived → Active

birth: default Draft; the factory accepts Draft | Active only (as Partner does).
no Cancelled state — cancelling is Archive from Draft/Planned.
```

The status moves through a dedicated `PUT /{id}/status` endpoint that names the target state; the handler routes
the target to the matching guarded method (target `Active` is `Restore` from Archived, `Reopen` from Completed,
`Activate` otherwise — the same routing shape as `ChangePartnerStatusCommandHandler`). Status is **not** settable
through the full-replace edit: a lifecycle is a guarded machine, and a status field echoed back from a read and
never touched would either revive a state by accident or force a compare-and-ignore.

### D3 — Archive is unconditional: it has nothing to do with projects

An earlier framing had a rule — "cannot archive (or complete) a campaign with an open project" — and a plan to
enforce it by passing the fact into the aggregate (`Archive(nowUtc, hasOpenProjects)`, the `nowUtc` manoeuvre,
since the domain cannot query another aggregate). That rule is **dropped**. Archiving a campaign is a pure
visibility act: it declutters the list, and any projects the campaign will one day own are independent of it.

This is a **deferred decision, not a killed one**. Projects do not exist yet, so the rule has no teeth to lose
today, and re-introducing it later is additive and compiler-guided: `Archive(nowUtc)` → `Archive(nowUtc,
hasOpenProjects)` when `IProjectRepository.HasOpenProjectsAsync` exists and *if* the rule turns out to matter.
Building the coupling now would wire the aggregate to a repository for an aggregate that does not exist — a
speculative dependency the YAGNI reading rejects. Recorded here so that "should archive check projects?" is
answered by a decision, not rediscovered as a gap.

### D4 — The accepted cost of the merge model: Restore loses progress

The merge model (D2) carries one known defect, inherited from Partner and made visible by Campaign's richer
progress axis:

```
a Completed campaign → Archive → Restore → comes back Active, not Completed.
  Archived overwrote the progress value; Restore hardcodes the target to Active (as Partner.Restore does).
  the campaign silently "un-completes" on restore.
```

Accepted, for the same reason D2 was: parity with Partner. If it bites, the fix is additive — Restore remembering
the pre-archive state — and does not change the stored shape. The two-axis model would not have this defect
(progress would survive archive/restore untouched); choosing merge is choosing this cost with eyes open.

### D5 — The period is a value object mapped with `OwnsOne`, not jsonb

`CampaignPeriod` holds `StartDate` and `EndDate`, both required, with the single invariant `StartDate <= EndDate`.
It follows the `vo-trycreate-single-source` pattern: `TryCreate` for the validator (returns the failure, → 400),
`Create` for the mapper (throws), the rule written once inside the VO.

The EF mapping is the established `OwnsOne` pattern — the same one `Partner.Address` uses — **not** jsonb:

```csharp
builder.OwnsOne(c => c.Period, period =>
{
    period.Property(p => p.StartDate).HasColumnName("StartDate").IsRequired();
    period.Property(p => p.EndDate).HasColumnName("EndDate").IsRequired();
    period.HasIndex(p => p.StartDate);
});
builder.Navigation(c => c.Period).IsRequired();
```

Two scalar `DateTimeOffset` columns on the `Campaigns` table, indexable and queryable — jsonb was rejected
precisely because the list filters by date. `HasColumnName` is explicit so the columns are `StartDate`/`EndDate`,
not the convention's `Period_StartDate`. `UtcDateTimeOffsetConvention` applies model-wide, owned types included,
so no per-property UTC handling is needed. This is why the list's overlap predicate translates to an index seek
on plain columns of the same table — no join. (`ComplexProperty` is used nowhere in the repo; `OwnsOne` is the
pattern.)

The VO lives at `Domain/Campaigns/ValueObjects/CampaignPeriod.cs`, private to the campaign for now, and gets
promoted to the SharedKernel if and when Project needs the same period.

### D6 — The list: search, status, type membership, date overlap, include-archived

```
Search            → Name, LOWER(...).Contains — the Contact precedent
Status            → parsed in the HANDLER via TryFromName → Result.Invalid on an unknown value
CampaignTypeIds   → membership / OR: CampaignTypeId = ANY(...). A campaign has one type, so ANDing
                    two ids is unsatisfiable and would empty every multi-value page (D5 of catalogues).
From / To (dates) → overlap: Period.StartDate <= To && Period.EndDate >= From, each bound independent.
                    "from" alone = ends after X; "to" alone = starts before Y; both = the real question.
                    This subsumes point-in-time and does not miss a campaign that spans the window.
IncludeArchived   → default false adds Where(Status != Archived); the front opts in explicitly.
```

Country is **not** a campaign filter — an earlier idea, withdrawn: countries belong to Projects, which sit inside
campaigns, not to the campaign itself. `CountAsync` and the page share the specification, so the total count
reflects the filters and never diverges from the page.

### D7 — `ManagerUserId` is a bare `Guid?`, unvalidated

The only unchecked id in the SRM write surface, on purpose: the Identity module is not built, so there is no
`/me`, no user table, nothing to validate against. It is `Guid?` (optional today; the intent is required once
users exist). The handler does **not** validate it — a comment says so explicitly, so the next reader does not
"fix" the omission. When users ship, this — and much else — gets revised.

### D8 — `GetByIdAsync` suffices; no `GetWithReferencesAsync`

Campaign holds no collections — its type and period are a scalar FK and an owned value object, both loaded with
the root. So, unlike Contact and Partner, there is nothing to eager-load and no full-replace-clears-unloaded-
collection trap. The repository exposes `GetByIdAsync` and the list query, and a comment records *why* there is
no references-loading method, so no one adds one by symmetry.

## Risks / Trade-offs

- **The merge model's Restore defect (D4)** → accepted, for house parity; additive to fix.
- **Archive ignores projects (D3)** → accepted as a deferred decision; additive to re-couple when Projects exist.
- **`ManagerUserId` is unvalidated (D7)** → accepted; the Identity module will force a revision here regardless.
- **Status/date contradictions are permitted.** A campaign may be `Active` with a future `StartDate`, or
  `Planned` with a past one — the two axes are not cross-validated. Only `StartDate <= EndDate` is enforced.
  Decided: keep it simple; a human sets status, and the machine does not police it against the clock.
