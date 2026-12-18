## Why

The project code `YEAR-TYPE-COUNTRY-NN` takes its `YEAR` from the project's **start date** today. That conflates
two things: when the work starts, and which program year the project belongs to. They differ — a project planned
in one year for a program year of another. It also locks the start date out of editing, because changing it would
desync the code.

This change makes the code year an **explicit first-class field** — `Project.Year` — supplied at create and used to
compose the code, removing every use of the start year for the code. The year is validated (`2025 ≤ year ≤ current
year + 10`). As a consequence the start date stops feeding the code and becomes free to edit (opened by a following
change); the code-regeneration boundary shifts from "start year" to "year field".

## What Changes

- Add a stored `Project.Year` (an `int`), supplied at **create** (required) and used to compose the project code.
  The code becomes `Year-TYPE-COUNTRY-NN`; **no code path reads the start year** anymore.
- **Validate** the year: at least `2025` and at most `currentYear + 10` (a named horizon). The floor is a domain
  invariant; the dynamic ceiling is an application validation (it needs the clock).
- **Year is create-only** — not editable here. Like the other code-feeding references, editing it later needs the
  deferred code-regeneration flow (it is part of the code). This change **swaps** the code-feeding set: the start
  year leaves it, `Year` enters it.
- Reads expose `year`. A migration adds the `Year` column.
- `Year` and the start date are **independent** — no rule ties them (a project may have `Year` 2026 and a start in
  2025).

## Capabilities

### Modified Capabilities
- `project-persistence`: the project stores a `Year` column; the code's `YEAR` segment is that field, not the start
  year.
- `project-api`: create requires a validated `Year` (`2025 ≤ year ≤ currentYear + 10`) and composes the code from
  it; the code-feeding set that the deferred editor owns swaps the start year for `Year`, freeing the start date.

## Impact

- **Domain**: `Project` gains `int Year` (stored). The factory takes `year` and guards a floor invariant
  (`year ≥ 2025`, a `MinProjectYear` const). No clock in the domain.
- **Application**: `CreateProjectCommand` gains `int Year`; its validator enforces `2025 ≤ Year ≤ currentYear + 10`
  (injecting `TimeProvider` for the ceiling). `CreateProjectCommandHandler` composes the code with `request.Year`
  (dropping `period.StartDate.Year`) and passes `Year` into `Project.Create`. `ProjectDto` / `ProjectListItemDto`
  gain `int Year`; `ProjectMappers` maps it.
- **Api / Contracts**: `CreateProjectRequest` gains `int Year`; `ProjectResponse` / `ProjectListItemResponse` gain
  `int Year`.
- **Infrastructure**: `ProjectConfiguration` maps a required `Year` column; regenerate the migration.
- **Tests**: domain (year stored; floor guard); application (validator floor/ceiling with a fixed clock; the code
  is composed from `Year`, not the start year); mapper exposes `year`.

> Migration adds a `Year` column (dev DB recreated — no backfill; in a real deployment it would backfill from the
> start year). This is change **#1**; a following change opens the now-freed start date (and the full period) on
> update. Editing `Year` itself stays deferred to the code-regeneration flow.
