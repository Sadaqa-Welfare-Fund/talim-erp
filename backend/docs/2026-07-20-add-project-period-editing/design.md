## Context

`add-project-year-code-source` moved the code's year to the `Year` field, freeing the start date from feeding the
code. Two things follow: the period can now be fully editable, and "no end date" should be an explicit choice
rather than an ambiguous default. This change adds a required `isOngoing` gate (validation only) on create and
update, and opens the whole period on update.

## Goals / Non-Goals

**Goals:**
- Create and update force an explicit ongoing/fixed-term choice via `isOngoing` XOR `endDate`.
- The update edits both the start and end dates.
- Reads expose a computed `isOngoing`.
- One source of truth for "has no end": the nullable end date.

**Non-Goals:**
- No stored `isOngoing`.
- No `Year` editing (it feeds the code — deferred to the code-regeneration flow).
- No rule tying `isOngoing`/dates to `Year`.

## Decisions

### D1 — `isOngoing` is input + computed read, never stored

On create/update `isOngoing` is a **required** field used only for validation; it is not passed to the domain and
not persisted. On reads it is **computed** (`Project.IsOngoing => Period.EndDate is null`). The single source of
truth is the end date; the flag never outlives the request, so it cannot drift.

### D2 — The exclusive-or rule (create and update)

```
isOngoing = true   → endDate MUST be null      (else "an ongoing project has no end date")
isOngoing = false  → endDate MUST be present   (else "an end date is required")
```
| isOngoing | endDate | result                    |
|-----------|---------|---------------------------|
| true      | null    | OK — ongoing              |
| true      | set     | rejected (contradiction)  |
| false     | set     | OK — fixed-term           |
| false     | null    | rejected (end required)   |

`isOngoing` is required, so an omitted flag is itself a validation error.

### D3 — The update opens the whole period (start now free)

The update slice gains `startDate` (required — a project always has a start), `endDate` and `isOngoing`. The domain
gets `SetPeriod(DateTimeOffset start, DateTimeOffset? end)`, which rebuilds the period via `ProjectPeriod.Create`
(reusing `start ≤ end` and the null-end allowance). This is safe **because the code's year is the `Year` field**,
not the start — editing the start desyncs nothing. `Year` itself stays create-only.

### D4 — Handler wiring

- Create: after validation, `endDate` already flows into the period; `isOngoing` is validator-only.
- Update: the handler calls `project.SetPeriod(request.StartDate!.Value, request.EndDate)` alongside
  `project.SetDetails(...)`. Both mutate the loaded aggregate; the transaction behavior commits once.

## Risks / Trade-offs

- **`isOngoing` required is a breaking input change** → acceptable (greenfield, single client); it is the point.
- **Start date now editable** → safe post year-code; the only date rule is `start ≤ end`, enforced by
  `ProjectPeriod`.
- **Redundant `isOngoing` + `endDate` at the boundary** → intentional (the redundancy is the validation); gone
  after the request.

## Open Questions

None — required input, exclusive-or, update opens the full period, computed read. `Year` editing stays deferred.
