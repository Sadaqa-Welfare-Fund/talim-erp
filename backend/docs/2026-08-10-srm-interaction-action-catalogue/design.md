## Context

The feed filters by `action` and nothing tells a client what to send. There are around thirty codes, written by
about forty event handlers across five aggregates, and they are PascalCase identifiers (`ProfileUpdated`,
`AssessmentRatingRetracted`) that no user would type.

The codebase has already ruled on the tempting shortcut. `partner-audit-trail` requires activity labels to be
*derived, not mapped*:

> *"An action the backend introduces later SHALL therefore render with a correct label and no frontend change."*

A hardcoded list of codes in the client is the same failure that requirement exists to prevent, one layer down:
it works until a module adds an action, and then it is quietly wrong with nothing failing.

## Goals / Non-Goals

**Goals:**
- A client can populate an action filter with values that exist.
- The list maintains itself: a new action appears without a code change anywhere.
- Each action says which entity types record it, so a client filtering by type can narrow the offered values.
- Same gate as the feed.

**Non-Goals:**
- Any change to the feed endpoint or its filters.
- Caching. The tables are small and nothing has been measured; adding a cache now would be optimising a query
  whose cost is unknown, and a stale catalogue is a filter offering values that no longer exist.
- Counts per action. A number beside each code would be a second thing to keep true and would answer a question
  ("how much of this happened") the feed's own total already answers once filtered.
- Localised or humanised labels. The client already derives a readable label from the code, and doing it twice
  in two places is how the two diverge.

## Decisions

### Read the codes from the data, not from a declaration

A `DISTINCT` projection per log, merged in the handler.

> **Corrected on contact with the framework.** This first said "five criteria-only specifications projecting
> `DISTINCT action`". `Ardalis.Specification` 9.3.1 has no `Distinct()` in its builder — the surface is
> `Where`/`Select`/`OrderBy`/`Skip`/`Take`/`PostProcessingAction`, and `PostProcessingAction` runs **in memory
> after materialisation**. A specification would therefore pull every row's action string out of all five tables
> to deduplicate a few dozen values, which is the opposite of what this read is for.
>
> So the query lives in the repository as a direct EF projection, which is what this module already does for the
> one other set-based aggregate it has: `PartnerAssessmentRatingRepository.GetCriterionAveragesAsync` runs its
> `GROUP BY` the same way and carries a comment saying why. Same shape, same reason, same place.

*Alternative rejected — a declared list in the backend (a SmartEnum of every action).* It would be typed and
orderable, and it would rot exactly like the client-side list this change exists to avoid: the codes are string
literals passed to `XxxActivityLog.Create(...)` at around forty call sites, so nothing would force the declaration
to keep up. A code recorded but undeclared would be filterable and unlistable; a code declared but never recorded
would be offered and return nothing. Reading the data cannot produce either.

*Alternative rejected — deriving the codes by reflecting over the domain-event handlers.* Clever, brittle, and
wrong in the same direction: it would list what the code *can* record rather than what it *has*, so a handler
added today would advertise a filter that returns nothing until somebody triggers it.

### Merge in the handler, the way the feed does

Same composition the feed uses — dispatch per log, merge, and for the same reason: it is this module's
established answer to reading across aggregates, and it needs no proof that a five-way set operation translates.
Here the merge is trivial, because a distinct list of short strings is small whatever the table holds.

### Group by entity type rather than returning a flat list

Each code carries the types recording it. A flat list would make the client offer `Blocked` to somebody filtering
partners — a filter guaranteed to return nothing, which reads as "there is no blocked partner activity" when the
truth is "partners cannot be blocked".

The types are named with `SrmModule`, the same vocabulary the feed's `entityTypes` filter takes, so a client
compares them directly instead of translating.

### No filters on the catalogue

It answers what the vocabulary is, not what is in view. A catalogue narrowed by the feed's current window would
make the control's contents move as the reader adjusts an unrelated filter, and an action recorded once last year
would silently stop being selectable — which is precisely when somebody is looking for it.

### Sorted, so a control does not reshuffle

The order is the codes', ascending. Nothing about the data implies a meaningful order — these are labels, not a
sequence — so alphabetical is the one that is stable and explicable. Without it, `DISTINCT` returns whatever the
scan produced, which can differ between requests over the same data.

## Risks / Trade-offs

**Five DISTINCT scans per request** → One per log, criteria-only, over an indexed column of at most a few dozen
values. If it ever matters, the index on `Action` is the fix and caching is the second one — but measuring comes
first, and neither is warranted by anything observed.

**The catalogue reflects history, not capability** → An action a module can record but never has is absent, so a
filter for it cannot be offered until it happens once. That is the intended reading — the control offers what can
be found, not what is theoretically possible — and it is the direction that never advertises an empty result.

**A retired action lingers** → A code stops being written but its historical rows remain, so it stays offered.
Correct: the rows are still findable, and hiding the filter for them would make history unreachable through the
one control built to reach it.

**Notes and Documents are absent until they have logs** → The catalogue reports what the five logs hold, so those
two contribute nothing today and contribute automatically when their logs land. Nothing to change here when they
do.

## Migration Plan

None. No schema change, no data movement, no new permission — it reuses the feed's.

Rollback is removing the endpoint; nothing else reads through it.

## Open Questions

None. The one that would have been open — whether the client should instead ship the list — is answered by the
`partner-audit-trail` requirement this change is the backend half of.
