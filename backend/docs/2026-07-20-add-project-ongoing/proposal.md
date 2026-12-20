## Why

A project's period currently requires **both** a start and an end date (`ProjectPeriod` — start and end required,
`start <= end`). Real programmes include **ongoing** projects with no fixed end (open-ended relief, standing
services). Those cannot be modelled today: an end date is mandatory. This change makes the end date optional so an
ongoing project is a first-class case — start required, end absent.

## What Changes

- **BREAKING** (domain) `ProjectPeriod` — the end date becomes **optional**. The invariant becomes
  `end is null || start <= end`. A period with no end is an ongoing project.
- Create and edit accept an omitted `endDate`; when supplied it must be on or after the start.
- The `EndDate` column becomes **nullable** (migration; dev DB recreated).
- The list's date-overlap filter treats an ongoing project as "ends after any date": a `from` bound matches when
  `EndDate is null` OR `EndDate >= from`. The `to` bound is unchanged (it tests the start).
- Reads expose a nullable `endDate`; an ongoing project reports no end.
- The computed project code is **unaffected** — the year comes from the *start* date, which stays required.

## Capabilities

### New Capabilities
<!-- none -->

### Modified Capabilities
- `project-persistence`: the `EndDate` column becomes nullable; the period stores an open end.
- `project-api`: create and edit no longer require an end date; the list's date filter treats a missing end as
  open-ended.

## Impact

- **Domain**: `Domain/Projects/ValueObjects/ProjectPeriod.cs` — `EndDate` nullable, invariant relaxed; `Create`/
  `TryCreate` accept a null end.
- **Application**: `CreateProject`/`UpdateProject` validators — end optional, `end >= start` only when present;
  `ProjectsListSpecification` — the `from` predicate is null-aware.
- **Infrastructure**: `ProjectConfiguration` — `EndDate` not required; a migration making the column nullable.
- **Api / Contracts / DTOs**: `EndDate` nullable on the request, DTO and response.
- **Tests**: period allows a null end (`start <= end` only when both present); create/edit with no end; the list
  `from` filter includes ongoing projects.

> Sequenced **first** among the project follow-ups so the later `Delayed` derivation (in `add-project-on-hold`) is
> born null-aware: an ongoing project (no end) is never delayed.
