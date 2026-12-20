## Context

SRM carries eleven editable catalogues today (PartnerTypes, ProgramAreas, RedFlags, Tags, …). They are
identical in shape: an `AuditableEntity, IAggregateRoot` with `Name` and `IsActive`, a globally unique index
on `Name`, a bespoke repository, four flat CRUD endpoints under `/api/srm/catalogues/<slug>`, and a listing
ordered by name. None of them references another catalogue.

`AssessmentCriterion` is the first catalogue with a parent. A criterion is meaningless without the partner
type it evaluates: "Distribution" is a question about an NGO, not a free-standing lookup value. That single
fact drives every decision below, and it forces exactly two deviations from the established shape — no more.

A follow-up change will record a 1–5 rating per criterion per partner and compute a partner-level score. This
change deliberately stops before that, but several decisions here are made with it in view; those are called
out.

## Goals / Non-Goals

**Goals:**

- Model the per-partner-type evaluation instrument as a first-class catalogue.
- Stay on the established catalogue shape everywhere the parent link does not force a deviation, and document
  the deviations that it does force.
- Guarantee that a criterion referenced by a future rating always resolves — no deletes, ever.
- Serve an administrative screen that lists every partner type's criteria at once, including retired ones.

**Non-Goals:**

- Recording ratings, computing partner scores, and deciding how retired or unanswered criteria affect a
  denominator. All of it belongs to the follow-up rating change.
- Grouping criteria into areas or sections. The model is flat: a criterion hangs directly off a partner type.
- Weights, per-criterion scales, and display ordering. The rating is a uniform 1–5 with an unweighted mean, so
  none of these need a column yet.
- The admin UI. It is a separate frontend change; this one only shapes the API it will consume.
- Server-side grouping of criteria by partner type.

## Decisions

### Aggregate root from day one, not a child entity of PartnerType

`AssessmentCriterion` is `AuditableEntity, IAggregateRoot` in
`Domain/Catalogues/AssessmentCriteria/Aggregates/`, with its own bespoke repository, and holds `PartnerTypeId`
as a plain foreign-key `Guid`. `PartnerType` gains no navigation collection and is not modified at all.

*Alternative considered:* making criteria a child collection of the `PartnerType` aggregate, so the parent
could enforce name-uniqueness across its own children in memory. Rejected. Criteria are addressed, listed and
edited individually across all types by the admin screen — loading a partner type to touch one criterion is
the wrong granularity, and the cross-type list would have to load every partner type with its children. The
sibling repository (`sadaqa_erp`) has the empirical result: its `FaqItem` began as a child of `FaqCollection`
and had to be promoted to an aggregate root later, costing a new repository, new routes, a membership entity
and a migration. Starting where that one ended up is free.

Consequence: the `(PartnerTypeId, Name)` uniqueness rule cannot be an in-memory aggregate invariant. It is
enforced the way every other catalogue enforces uniqueness — a check in the application layer plus a unique
index as the backstop.

### One partner type per criterion, not a many-to-many

A criterion belongs to exactly one partner type. "Communication" under NGO and "Communication" under
Government Agency are two independent records with independent ratings.

*Alternative considered:* a shared criterion catalogue joined to partner types, so one "Communication" record
serves several types. Rejected as unneeded complexity: it buys cross-type comparability that nothing asks for
yet, at the cost of a join entity and per-type overrides. If cross-type comparison is ever wanted, that is the
retrofit — noted here so the trade-off is on the record rather than rediscovered.

### `PartnerTypeId` is required and immutable

Set in the factory, never exposed by a setter, and absent from the update command. Update carries `Name` and
`IsActive` only.

Reparenting a criterion would silently re-scope every rating already recorded against it — a partner assessed
on an NGO criterion would suddenly hold a rating against a Government Agency criterion. There is no use case
that justifies that risk. Recreating under the correct type and retiring the original is the supported path.

### Nested create route, flat read and update routes

```
POST /api/srm/catalogues/partner-types/{partnerTypeId}/assessment-criteria   body: [{ "name": "..." }]
GET  /api/srm/catalogues/assessment-criteria?partnerTypeId=&activeOnly=
GET  /api/srm/catalogues/assessment-criteria/{id}
PUT  /api/srm/catalogues/assessment-criteria/{id}                            body: { name, isActive }
```

The asymmetry is deliberate. Create is the only operation where the parent must be supplied, and putting it in
the path makes a criterion without a partner type unrepresentable — there is no missing or mismatched
`partnerTypeId` field to validate. It also keeps the bulk body a bare top-level JSON array
(`List<CreateAssessmentCriterionItem>`), matching all eleven existing catalogues. Read and update are keyed by
the criterion's globally unique id; repeating the parent in those paths would only create the opportunity for
path and record to disagree.

*Alternative considered:* keeping every route flat and moving the parent into the create body as
`{ partnerTypeId, items: [...] }`. That trades a route deviation for a body deviation — one deviation either
way, none is free — and reintroduces the empty/unknown-`partnerTypeId` validation the nested route removes.

The same split already exists in the sibling repository: `sadaqa_erp` exposes `/cms/faq/items` flat and
`/cms/faq/collections/{id}/items` nested.

*Alternative considered and rejected:* a nested list route
(`GET /partner-types/{id}/assessment-criteria`) alongside the flat one. It would duplicate a query,
specification and endpoint to serve data the flat list already returns under `?partnerTypeId=`.

### Composite uniqueness on `(PartnerTypeId, Name)`

The unique index is composite, not on `Name` alone. Checked case-insensitively in the application layer on
create and update, exactly as the other catalogues check theirs, with the index as the database backstop.

This is the second and last deviation from the established catalogue shape, and it follows directly from
per-type ownership: forcing global name uniqueness would mean the first type to claim "Communication" blocks
every other type from having one.

### Retire, never delete

The API exposes create, get, list and update — no delete. Retirement is `IsActive = false` through the normal
update, and the record stays.

This is what makes the future `PartnerAssessment` foreign key permanently resolvable: no orphaned rating, no
dangling id, no need to decide what a rating against a deleted criterion means. The alternative is visible in
the sibling repository, where `DeleteFaqItemCommandHandler` needs a second repository, a cross-aggregate
specification and a user-facing error path purely to refuse deletion of a referenced item. Not offering delete
skips all of it.

### No `Activate()` / `Deactivate()` methods on the aggregate

All eleven existing catalogues define `Activate()` and `Deactivate()`, and a repository-wide search finds
**zero** call sites — the active state is set through `Update(name, isActive)`. This change does not reproduce
the dead pair. `Create` and `Update` only.

*Alternative considered:* dedicated `/retire` and `/restore` endpoints, which is what `sadaqa_erp` does for
`FaqItem` (`/archive`, `/unarchive`), and which would give the methods a caller. Rejected here because the
stated goal is to match the existing catalogues, and they toggle through update. Cleaning up the dead methods
in the other eleven is separate work, out of scope for this change.

### `Name + IsActive` only — no weight, scale, description or display order

The rating will be a uniform 1–5 with an unweighted mean, so a per-criterion scale and weight have no column
to justify. Listing is ordered by name, matching every other catalogue.

Known consequence: an administrative form renders its criteria alphabetically, which is arbitrary as a
question order. Accepted for now. `DisplayOrder` is an additive migration if the UI needs it, and the shape it
should take is already settled by precedent — a dedicated reorder command taking the full ordered id list,
validating it is an exact permutation and renumbering densely, never an `order` field editable through the
update.

### The list response carries `PartnerTypeId`, not `PartnerTypeName`

The admin screen renders an accordion whose sections are partner types and whose rows are that type's
criteria. That screen is driven by the partner types list, not by the criteria list — a partner type with zero
criteria still needs a section, and no criteria list can ever produce one. So the client already holds the
partner types with their names, fetches the criteria unfiltered, and groups by `PartnerTypeId`.

Denormalizing `PartnerTypeName` into the response would therefore serve nothing, while adding a cross-aggregate
lookup (`IPartnerTypeRepository.ListByIdsAsync`) to the list handler. Leaving it out keeps
`AssessmentCriteriaListSpecification` a plain `OrderBy(Name)` with two optional filters — structurally
identical to `PartnerTypesListSpecification` — and keeps the handler single-repository.

*Alternative considered:* a server-side grouped endpoint returning
`[{ partnerTypeId, partnerTypeName, criteria: [...] }]`. It matches the screen exactly and could include empty
partner types, but it is a bespoke shape no other catalogue has, and the query it really expresses — "partner
types with their criteria" — belongs to the partner type slice, not this one. At the realistic data volume
(tens of types, tens of criteria each) two plain requests cost nothing.

### Absent from the aggregated catalogue directory

`GET /api/srm/catalogues` is not extended with an `assessmentCriterion` key. Its own contract, quoted from
`GetCataloguesEndpoint`, already draws the line: *"This is the directory: `{ id, name }`, active rows,
`srm.access`. It is not the catalogue admin surface."* A criterion is not a picker value — it is read against a
specific partner type — and the directory's flat `{ id, name, code }` item has nowhere to put the parent scope.
Adding it would force a shape change on a contract shared by twenty-plus catalogues to serve a consumer that
does not exist.

### Reuses existing permissions

`srm:catalogues.manage` for create and update, `srm:catalogues.read` for get and list — identical to every
other catalogue. No new permission is introduced.

## Risks / Trade-offs

**A future partner-facing assessment screen will hit a permission mismatch** → The criteria list sits behind
`srm:catalogues.read`, which an assessor rating a partner may not hold. The fix belongs to the rating change
and is already identified: expose the criteria together with their ratings through a partner-scoped read
(`GET /api/srm/partners/{id}/assessment`) behind partner permissions, rather than widening this catalogue's
read permission. Recorded so it is not discovered after that screen is built.

**Bulk create skips duplicates silently** → It responds `201` with no body whether it inserted three criteria
or zero, so an administrator re-entering an existing name gets no feedback. This is inherited from all eleven
catalogues, and diverging here would make this endpoint the odd one out. Mitigation is client-side: the admin
screen holds the full list already and can reject the duplicate before sending. Flagged for the frontend
change so it is not reported later as "saving does nothing".

**A criterion added after a partner has been assessed changes what a completed assessment covers** → Out of
scope here, but the shape of this catalogue is what the follow-up will have to reason about. The catalogue is
identical under either resolution (computing scores live against the current criteria, or freezing them when
an assessment is closed), so this change does not constrain that decision. There is no precedent for it in
either repository — it will have to be designed rather than copied.

**Composite uniqueness invites a `Name`-only lookup by mistake** → Any specification or repository method that
resolves a criterion by name must take the partner type id too; a name alone does not identify a criterion.
The by-name specification is therefore defined as by-name-within-partner-type, with no name-only variant, so
the mistake is not reachable from the API surface.

**Changing a partner's type strands its ratings against the old type's criteria** → Real, and entirely
contained in the future `PartnerAssessment` table; nothing in this change makes it better or worse. Noted so
the rating change addresses it deliberately.

## Migration Plan

One EF migration adds the `AssessmentCriteria` table: `Id` (PK), `PartnerTypeId` (FK to `PartnerTypes`,
required, restrict on delete), `Name` (required, max length 120), `IsActive` (required), plus the standard
audit columns, and a unique index on `(PartnerTypeId, Name)`.

Purely additive — no existing table, column, contract or endpoint changes. Nothing to backfill: the catalogue
starts empty and is populated through the bulk create endpoint, the same way the other catalogues are (the
repository has no seeders). Rollback is dropping the table; no other code path reads it yet.

## Open Questions

None blocking implementation. Deliberately deferred to the follow-up rating change, and listed here so they
are not mistaken for oversights: whether retired criteria count toward a partner's score, how unanswered
criteria affect the denominator (`int?` rather than a `0` sentinel is already the intended answer, so that
"unrated" never silently reads as the lowest score), whether a score is computed live or frozen when an
assessment is closed, and how a partner changing type is handled.
