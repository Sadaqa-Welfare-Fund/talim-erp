## Context

Five activity logs, now readable across parents (`srm-activity-log-cross-parent-read`). What is missing is the
thing that reads all five at once and calls it a feed.

The module already has an answer for reading across aggregates, and it is not a query that spans tables:

```csharp
// GetSrmOverviewQueryHandler
var campaigns = await DispatchAsync(modules, SrmModule.Campaigns, new GetCampaignStatisticsQuery(), ct);
var partners  = await DispatchAsync(modules, SrmModule.Partners,  new GetPartnerStatisticsQuery(),  ct);
...
```

> *"The composite restates nothing: it reuses the query each module's endpoint uses, so a metric added there
> appears here with no change, and the two cannot drift apart in what a number means."*

The feed is the same problem with an ordering on top. It follows the same shape.

## Goals / Non-Goals

**Goals:**
- One endpoint answering "what happened lately, anywhere", paged, newest first, with an exact total.
- Items that say what happened, to what, by whom and when — including the entity's name.
- Four filters that combine, applied in the database.
- An auditing permission that is not implied by any resource permission.
- No new table, no migration, no second write path.

**Non-Goals:**
- Notes and Documents. They have no log yet; each is its own change and joins the feed by being dispatched like
  the other five.
- Per-row permission filtering. A later refinement, and non-breaking — see below.
- A unified `InteractionLogs` table. The triggers that would make it necessary are listed under Risks.
- Anything cross-module (Identity role grants, notification deliveries). Separate databases, separate change,
  integration events.
- Any frontend work.

## Decisions

### Compose through the mediator; do not query across tables

The handler dispatches one cross-parent read per log and merges the results in memory.

*Alternative rejected — a five-way `Concat` in EF translated to `UNION ALL`.* It is the better shape for deep
pages and it is where this ends up if the merge is outgrown. Rejected now for two reasons, either sufficient: it
has no precedent in a module whose established answer to cross-aggregate reads is mediator composition; and it
rests on EF Core translating a five-way `Concat` of projections into a single statement, which would have to be
proven before anything could be built on it. Composition needs no such proof, and the endpoint contract does not
change if the implementation behind it is later swapped for the union — which is what makes starting here cheap
to leave.

*Alternative rejected — a dedicated read model written on every activity write.* That is the unified table, and
it is a bigger change that also has to answer backfill. Not yet.

### The merge is a k-way top-N, and the per-log reads must be top-N to match

Serving global rows 41–60 requires the top 60 from every log, because all twenty could come from one. Asking each
log for *its* rows 41–60 returns a plausible, wrong answer with rows silently missing. This is why the enabling
change exposes a row count rather than a page, and the property is restated here because this is the code that
would get it wrong.

```
        log A  ────┐
        log B  ────┤
        log C  ────┼──▶  merge, sort by (OccurredOnUtc desc, Id desc)  ──▶  Skip((P-1)*S).Take(S)
        log D  ────┤     each contributing its top P*S
        log E  ────┘
```

### The total is the sum of five exact counts

Each log counts its matching rows; the feed sums them. Exact, and it costs five round trips. The alternative —
omitting or estimating the total — makes the paging controls unable to say where they end, which for an audit
screen is worse than the round trips.

### Page depth is bounded twice

Once by `paged-query-bounds`, which every paged read in this module honours. Once more by what the merge costs:
`P × S` rows fetched from each of five logs. A cap on depth turns an unbounded cost into a refused request, which
is the honest failure. `paged-query-bounds` already has the shape for this — it rejects an offset that would
overflow — so this is the same idea with a lower ceiling and a stated reason.

### `SrmModule` is the entity-type vocabulary — reused, not reinvented

It already exists, already pairs each module with its read permission, and its `Name` is already a wire contract
for `?modules=` on the overview and `?types=` on the catalogue directory. A parallel enum would give callers a
second vocabulary for the same set and two lists to keep in step.

A type excluded by the filter is a query never dispatched — the same property that makes the overview's `modules`
selection worth having, rather than fetching and discarding.

### Entity names are resolved on read, in batches, and their absence is survivable

A second resolver beside `ActivityActorNameResolver`, doing for the subject what that one does for the actor: one
`ListByIdsAsync` per entity type present on the page, never one per row, and none for a type the page did not
return. All five aggregates already expose `ListByIdsAsync`.

Resolved rather than snapshotted, and the reasoning is worth keeping because this codebase just made the opposite
call: an assessment rating's criterion name is snapshotted, because there the name *is* the judgement being
recorded. Here the name is a pointer — the reader wants to reach the record as it is now, and a renamed partner is
the same partner. Snapshotting would also mean a column on five tables and a backfill, for a worse answer.

An unresolvable name leaves the item without one rather than dropping it. Losing the record of an act because its
subject cannot be named would be an audit trail lying by omission; `ActivityActorNameResolver` takes the same
position on a stamp it cannot resolve.

### The permission is an auditing right, not a resource right

`srm:interactions.read`, held by few, implied by nothing.

The feed aggregates descriptions of records a caller may not be entitled to open. The descriptions carry no field
values — that is a property the update-logging design guarantees by construction — but once entity names are
resolved the feed does disclose which partners, contacts and projects exist and who has been working on them.

The direction of the choice is the argument for it: starting narrow and widening later is additive and breaks
nobody, while starting wide and narrowing later takes away access people already had, which is an incident.

**Per-row permission filtering stays available and non-breaking.** It only ever removes rows, so it can be added
without changing the contract, and `SrmModule.ReadPermission` already pairs each type with the permission such a
filter would consult. Not doing it now is a scope decision, not a door being closed.

## Risks / Trade-offs

**Ten round trips per page, before name resolution** → Five reads and five counts, plus up to five name lookups.
Fifteen queries for an audit screen is acceptable. If it ever matters, the counts are the first thing to make
optional and the union is the structural fix.

> **Corrected after implementation.** This paragraph originally claimed the fifteen queries "are all indexed
> point or range reads". They are not, in two ways, and the sentence was removed rather than softened because it
> was the kind of claim a later reader would rely on.
>
> - **The five counts are whole-table aggregates on the unfiltered screen.** `CountRecentAsync` builds the
>   criteria-only specification, so with no filter each one is `SELECT COUNT(*)` with no `WHERE` — five of them
>   on every page load, including the default one nobody filtered. This is the larger of the two and it grows
>   with the audit history. It is also what the same paragraph already anticipates by naming the counts as the
>   first thing to make optional.
> - **`?actorUserId=` has no index behind it.** `CreatedBy` is unindexed on all five log tables, so that filter
>   is served by scanning the `(OccurredOnUtc, Id)` index and discarding non-matching rows. The shape that would
>   serve it is `(CreatedBy, OccurredOnUtc DESC, Id DESC)`, and `?action=` would want the same on `Action`.
>
> Neither index is being added yet, deliberately. Ten indexes across five append-only tables written on every
> mutation is a permanent write cost paid for two optional filters, on tables that are small today. An index
> here stays purely additive — no contract changes when one is added — so the reversible order is to measure
> first. The trigger already exists two paragraphs below: *a combined filter that cannot be served fast*.

**Deep paging fetches `P × S × 5` rows to return `S`** → Bounded by refusing pages beyond a stated depth rather
than serving them slowly. Users read the first pages of a feed; the filters are how someone reaches older
activity, which is also why the filters are in this change rather than a later one.

**Names are current, not historical** → Deliberate, stated in the spec, and the note explains why the opposite
call was right for assessment criteria. The risk is a reader assuming otherwise; the mitigation is that the
description text — which *is* historical — carries the recorded wording unaltered.

**The feed's completeness is bounded by what the logs record** → Notes, Documents, catalogue edits, logins and
reads are absent. Catalogues are absent by product decision. Notes and Documents are the next two changes. Reads
and logins are a different mechanism entirely (a gateway concern, not domain events) and are not planned.

**Triggers that mean the merge has been outgrown** — worth stating so this does not quietly become permanent:
page one exceeding a few hundred milliseconds; a combined filter that cannot be served fast; or the log count
growing past a handful, which Notes and Documents begin and any cross-module source would finish. Reaching any of
them is the signal to move to the unified table, behind the same endpoint.

## Migration Plan

No data movement — the feed reads rows that already exist. The one persisted addition is the permission key,
which the reconciler seeds from the manifest on startup as it does every other.

> **Corrected after implementation.** This section originally read "None. No schema change and no data
> movement". The data half stands; the schema half does not. The cross-parent read orders by
> `OccurredOnUtc DESC, Id DESC` over the whole log, which the existing `(<ParentId>, OccurredOnUtc)` index
> cannot serve — it leads with the parent id, and an ordering with no parent to filter by cannot use it. So
> `20260810030451_AddActivityLogFeedIndexes` creates `(OccurredOnUtc DESC, Id DESC)` on all five log tables.
> Index-only and online-safe, but a schema change all the same.

Rollback is removing the endpoint; nothing else in the module reads through it.

## Open Questions

None blocking. Two were settled during exploration and are recorded so they are not reopened:

- *Should the feed be gated per resource instead of by its own key?* No — auditing right, for the reasons above,
  with per-row filtering available later as a non-breaking refinement.
- *Should the entity name be snapshotted on the log row?* No — resolved on read, for the reasons above.
