## Context

Every SRM update endpoint is a full replace. The handler loads the aggregate, calls a sequence of setters
unconditionally, and stages the write:

```
partner.Rename(request.Name);
partner.SetContactDetails(...);
partner.SetPartnerType(...);
partner.SetCountries(...);
partner.SetServedProgramAreas(...);
partner.ReplaceBankAccounts(...);
await repository.UpdateAsync(partner, ct);
```

None of those setters raises an event, so none of them appends a log row. There is also **no single place inside
the aggregate where the previous state is still whole** — the setters are called one after another from the
handler, each overwriting its own slice. `TaskItem.Update` is the one exception, a single method that captures
`previousAssigneeUserId` before assigning and raises `TaskReassignedDomainEvent` on a difference. That precedent
is the shape this design generalises, one level up.

The obvious alternative — an EF `SaveChanges` interceptor emitting a full diff — was explored and rejected. It
carries seven distinct hazards (audit auditing itself, projection writes producing phantom rows attributed to the
wrong user, soft delete arriving as `IsDeleted: false → true`, owned value objects splitting into separate
entries, join rows for collections, interceptor ordering against the audit stamper, and row volume) and, decisively,
it copies **field values** — bank account numbers, IBANs, e-mail addresses — into a second table with a second
access surface. Its main selling point was free coverage of the twelve catalogue commands, and catalogues have been
ruled out of scope by product decision, so the point is moot.

## Goals / Non-Goals

**Goals:**
- Every edit of the six business aggregates leaves exactly one durable, attributable row.
- The row says which fields moved, well enough to be useful, without carrying a single value.
- No edit is ever silently lost, including edits the detection mechanism cannot see.
- No redundant row beside an act that already has its own.
- No change to any setter, mapper, validator, endpoint, permission or migration.

**Non-Goals:**
- Before → after values. That is what costs the most and carries the most risk; a reader who needs the previous
  value opens the record's history, not its audit line.
- The twelve catalogue update commands. Ruled out by product decision, not deferred.
- `UpdateDocumentMetadata`. `Document` has no activity log at all; it belongs to the documents-events change.
- A unified cross-module interaction log. This change writes to the five logs that already exist, and those rows
  carry over unchanged when consolidation happens.

## Decisions

### An "interaction" is a save, not a diff

The view this feeds is called Interaction History. A `PUT` that saves a form without altering a value **is** a user
interaction, and recording it is correct rather than a false positive. This reframing is what makes the cheap path
legitimate: the only argument that pushed towards the interceptor was avoiding phantom rows, and phantom rows are
not phantom under the feature's own definition.

### A dedicated seam, not a method on `IRepository<T>`

`IAggregateChangeProbe` is a new Application-layer contract with an Infrastructure implementation over
`SrmDbContext.ChangeTracker`.

*Alternative rejected — add `ModifiedPropertyNames` to `IRepository<T>` in the SharedKernel.* That interface is
today a deliberately empty marker over Ardalis' `IRepositoryBase<T>`. The first thing to enter it should be
something every repository needs; "which fields are dirty" is an auditing need, not a repository need, and putting
it there would hand the method — and its documented blindness — to Identity and Notifications as well. A separate
seam also gives the limitation a single home instead of making it an implicit promise of every write in the system.

Handlers keep depending on their bespoke repository for data (AGENTS §0 rule 4) and on the probe for this one
question.

### The deny-list lives inside the aggregate

`Partner.RecordComplianceUpdated(nowUtc, detectedFields)` filters `DueDiligenceStatus` out of its own argument
before deciding whether to raise. The handler passes the raw detected list and knows nothing about exclusions.

The aggregate is the only thing that knows which of its fields already raise events, because it is the thing that
raises them. Putting the list in the handler would separate the answer from the question, and the day a new
event-raising setter is added, the aggregate and its exclusion list would drift.

Deny-lists, read from the code:

| Aggregate / command | Setter that already raises | Excluded field |
|---|---|---|
| `UpdatePartner` | — none | *(empty)* |
| `UpdatePartnerCompliance` | `SetDueDiligenceStatus(…, nowUtc)` | `DueDiligenceStatus` |
| `UpdateContact` | `LinkToPartner(…, nowUtc)` | `PartnerId` |
| `UpdateCampaign` | `SetManager(…, nowUtc)` | `ManagerUserId` |
| `UpdateProject` | `SetDetails(…, managerUserId, …, nowUtc)` | `ManagerUserId` |
| `UpdateTask` | `Update(…)` raises `TaskReassigned` | `AssigneeUserId` |

A useful invariant falls out: **every setter that takes `nowUtc` is a setter that already has an event.** A future
setter gaining a `nowUtc` parameter is the signal that its aggregate's deny-list needs to grow with it — worth
stating in review.

### Two empty lists, two meanings

This is the rule that keeps the mechanism honest, and it is the easiest thing to get wrong:

```
detected == []                      → could not see it (owned VO, collection)
                                    → WRITE the generic row

detected != []  and  after
exclusion == []                     → already recorded by a specific event
                                    → WRITE NOTHING
```

Collapsing the two would either lose an address-only edit entirely (worse than any duplicate) or reintroduce the
redundant pair beside every reassignment.

### Partner needs two methods and two events

`UpdatePartner` and `UpdatePartnerCompliance` are separate commands with separate deny-lists writing to the same
log, so `ProfileUpdated` and `ComplianceUpdated` are separate actions with separate events and separate handlers.
This was a deliberate choice over one shared `Updated`: compliance is assessment data, the profile is identity
data, and the handlers are already split for that reason.

### Field names are derived, never mapped

`PartnerTypeId → "Partner Type"`, `AddressLine1 → "Address Line1"`. Split the PascalCase identifier, drop a
trailing `Id`/`UserId`. Same philosophy the `partner-audit-trail` spec already fixed for action codes: a derivation
covers fields nobody has written yet, where a lookup table rots.

It is imperfect on some identifiers (`TargetQty → "Target Qty"`). Accepted — the alternative is a table that must
be maintained forever to fix a handful of words.

### Order of operations in the handler

```
setters()                                 ← mutate the tracked aggregate
detected = probe.ModifiedPropertyNames(x) ← EF change detection runs here
x.RecordUpdated(nowUtc, detected)         ← aggregate filters, then decides
repository.UpdateAsync(x)
```

Uniform across all six, `TaskItem` included. Even though `TaskItem.Update` is a single method, the event cannot be
raised inside it: the detected list does not exist until after the mutation.

## Risks / Trade-offs

**Multi-column owned types and collections are invisible** → An address-only, period-only, languages-only or
bank-accounts-only edit falls back to the generic description. The fact is recorded, the detail is not. Mitigation
is the two-empty-lists rule, which guarantees the row exists; improving detection later is additive and cannot
break a caller, because the row was never conditional on it.

> **Corrected during implementation.** This design first said "owned value objects", which was wrong and would
> have been wrong in a load-bearing way. The boundary EF actually draws is **one column versus several**:
> `Partner.Address`, `Campaign.Period` and `Project.Period` are `OwnsOne` and invisible, but `Email`, `Phone`,
> `Whatsapp` and every SmartEnum are mapped with a converter to a single column and are therefore ordinary
> scalars of the root — detected and named. Coverage is better than designed, and the PII position is unchanged:
> what is reported is `Email`, never the address itself.
> `AggregateChangeProbePersistenceTests` pins both sides of the line.

**Sixteen files touched across six aggregates** → Mechanical repetition invites copy-paste drift, especially in the
deny-lists. Mitigation: the per-aggregate domain unit tests assert the suppression rule individually, so a
copy-pasted deny-list that names the wrong field fails its own aggregate's test.

**The probe is called before the write is staged** → Correct by construction (the aggregate is tracked from the
load), but a future handler that reorders the call after `UpdateAsync` would still work by accident and set a bad
example. Mitigation: state the order in the seam's own documentation, where a caller looks.

**No values means some questions stay unanswerable from the log** → "What was the website before?" cannot be
answered by this trail. Accepted deliberately; it is the same decision that removes the PII exposure entirely.

**Probe blindness could be misread as "nothing changed"** → Called out as a normative requirement on the seam
rather than left to a comment, because a caller acting on that inference would silently drop records.

## Migration Plan

None. No schema change — the five activity-log tables exist and their shape is unchanged. No backfill: edits made
before this change were never observed, and inventing rows for them would fabricate an actor and a timestamp.

Rollback is removing the six calls from the handlers; the events and handlers are inert without them.

## Open Questions

Both were resolved during implementation; recorded here so neither is reopened.

- **`Contact.LinkToPartner` and the primary marker.** It does clear the marker: `LinkToPartner` captures
  `PrimaryForPartnerId` before reassigning, nulls it, and raises `ContactPrimaryForPartnerChangedDomainEvent`.
  Both fields therefore already have rows of their own, and the contact's deny-list is
  `{ PartnerId, PrimaryForPartnerId }`.
- **`RiskLevel` detectability.** Detected. SmartEnums are mapped with a converter to a single column, which makes
  them ordinary scalars of the root — the same finding that corrected the blindness note above. A risk-level-only
  compliance edit therefore names the field rather than falling back to the generic description.
