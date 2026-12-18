## Why

Two defects share one surface — the four paged list specs — and neither is visible from inside the code that
carries it.

**The date windows exclude the day the caller asked for.** Every date filter in SRM compares an exact instant
against a timestamp column with an inclusive upper bound: `DueAt <= dueTo`, `CreatedOnUtc <= createdTo`,
`Period.StartDate <= to`. The lower bound survives this by accident — `>= 2026-07-29T00:00:00Z` covers the whole
of the 29th — but the upper bound at midnight matches only `00:00:00.000`. A caller asking for *"due today"*
(`dueFrom == dueTo == today`) gets back an effectively empty page. This is not hypothetical or
tasks-specific: `ProjectFilters.vue:37-40` and `campaigns/index.vue:64` already bind a date picker straight to
`d.toISOString()` and ship that midnight instant today, so Projects and Campaigns carry the defect in
production right now. Tasks merely inherits it.

The reviewer who found it on tasks proposed fixing it client-side. That is a compensation repeated across four
filters and every future client, for a rule no client can read off the contract — which makes it
contract-shaped, not client-shaped.

**Two of the four paged lists have no deterministic order.** `NotesListSpecification` breaks ties on
`CreatedOnUtc` with `.ThenByDescending(n => n.Id)` and documents exactly why: without a tiebreak, rows sharing
the ordering value have no defined relative order, so one row can appear on two pages or on none.
`TasksListSpecification` orders by `DueAt` — a column where collisions are the norm, not the exception, because
everything is due at end-of-day — with no tiebreak. `CampaignsListSpecification` orders by `Name`, whose index
is explicitly non-unique (`CampaignConfiguration.cs:48`). Notes solved this deliberately; two of its three
siblings never learned the lesson.

They land together because they are the same lesson at two altitudes: a paged list is a contract about *which
rows*, and both defects break it silently, with a plausible-looking page as the symptom.

## What Changes

- **BREAKING — date-window filter parameters become `DateOnly?`.** `dueFrom`/`dueTo` (tasks),
  `createdFrom`/`createdTo` (notes), and `from`/`to` (projects, campaigns) change from `DateTimeOffset?` to
  `DateOnly?` on the endpoint, the query, and the specification. An ISO date (`2026-07-29`) still binds; a full
  timestamp no longer does and is rejected as a validation error rather than silently truncated.
- **The window is expanded server-side to whole days, half-open.** `from` becomes the UTC instant at the start
  of that day; `to` becomes the UTC instant at the start of the *following* day, compared with `<`. So
  `?dueFrom=2026-07-29&dueTo=2026-07-29` selects the whole of the 29th. The lower bound's behaviour is
  unchanged; only the upper bound moves.
- **The days are UTC days.** The API takes no timezone and does not infer one. Stated in the spec rather than
  left to the reader, because "which day is 2026-07-29" is the one question this design has to answer and
  silence would answer it differently per deployment.
- **Every paged specification ends its ordering on `Id`.** Ten of the eleven needed it. The six lists:
  `TasksListSpecification` (`DueAt`), `CampaignsListSpecification` (`Name`, non-unique index),
  `ContactsListSpecification` (`Name`, non-unique), `PartnersListSpecification` (`Name`, non-unique),
  `ProjectsListSpecification` (`Code`, unique — added anyway, see below); `NotesListSpecification` already
  conformed. Plus the **five activity logs** — campaign, contact, partner, project, task — all ordered by
  `OccurredOnUtc` alone, the worst collider of the set because entries written in one transaction carry that
  instant identically. The scope beyond tasks and campaigns was found by the fitness function, not by reading.
  `ProjectsListSpecification` gets the key despite `Code` being uniquely indexed
  (`ProjectConfiguration.cs:26`) — deliberately, see the design note on why a rule a machine can check beats a
  rule with a documented exception.
- **Catalogue list specifications are out of scope, not exceptions.** All ten return their whole result set;
  with no page boundary there is nothing for a tied row to fall through.
- **The tiebreak is verified by discovery, not by enumeration**, following the precedent
  `paged-query-bounds` already set for paging validators (`PagedQueryBoundsTests.cs`): a list that ships
  tomorrow is covered without anyone remembering to cover it.
- **Frontend is out of scope.** The pickers that send `d.toISOString()` are on their own branches; this change
  makes their correct-looking input actually correct, and the follow-up is theirs.

## Capabilities

### New Capabilities

- `list-date-windows`: the rule for every date-range filter in SRM — parameters are dates, not instants; the
  window covers whole UTC days; the upper bound is exclusive of the day after; an omitted bound is unbounded on
  that side.
- `paged-query-ordering`: the rule that every paged read has a total order — an ordering that can tie SHALL end
  in a unique tiebreak, so a row cannot appear on two pages or on none, and the rule SHALL be verified by
  discovering paged specifications rather than listing them.

### Modified Capabilities

- `note-api`: the "written-date window" the list accepts is pinned to whole-day semantics rather than left as
  an unqualified window, and the newest-first ordering is pinned to end on the identifier.
- `campaign-api`: the period-overlap window's bounds are pinned the same way, and "ordered by name" is
  corrected — a campaign name has no uniqueness constraint, so it was never a stable order.
- `project-api`: same, for the project period window; "ordered by a stable field" is made explicit rather than
  left as a claim.
- `task-api`: the due-date window and the due-date ordering, both of which this change touches directly. This
  capability lives in `add-srm-tasks-aggregate` and reaches `openspec/specs/` when that change archives — which
  is why that change is a dependency below.

## Dependencies

```
add-srm-tasks-aggregate    TasksListSpecification, ListTasksQuery/Endpoint  (complete, unarchived)
```

The tasks list this change edits was created there and is not archived yet, so this lands after it.

## Impact

**Modified — filters**
- `Domain/Tasks/Specifications/TasksListSpecification.cs`, `Domain/Notes/Specifications/NotesListSpecification.cs`,
  `Domain/Projects/Specifications/ProjectsListSpecification.cs`,
  `Domain/Campaigns/Specifications/CampaignsListSpecification.cs`
- `ListTasksQuery` / `ListNotesQuery` / `ListProjectsQuery` / `ListCampaignsQuery` and their handlers
- `ListTasksEndpoint.cs:45-46`, `ListNotesEndpoint.cs:40-41`, `ListProjectsEndpoint.cs:38-39`,
  `ListCampaignsEndpoint.cs:43-44` — the `Query<DateTimeOffset?>` bindings
- A shared day-expansion helper in `SharedKernel`, so the four specs state the rule once

**Modified — ordering** (ten specifications)
- Lists: `TasksListSpecification`, `CampaignsListSpecification`, `ContactsListSpecification`,
  `PartnersListSpecification`, `ProjectsListSpecification`
- Activity logs: `CampaignActivityByCampaignIdSpecification`, `ContactActivityByContactIdSpecification`,
  `PartnerActivityByPartnerIdSpecification`, `ProjectActivityByProjectIdSpecification`,
  `TaskActivityByTaskIdSpecification`

**New**
- `Shared/Talim.Erp.Web/DateOnlyQueryBinder.cs` — binds the date bounds explicitly. Required because the
  framework binder maps an unparseable value to `null`, which for a filter silently removes the bound and
  returns every row (verified against FastEndpoints 8.2.0; see `design.md` §5)
- `tests/Talim.Erp.Architecture.Tests/PagedQueryOrderingTests.cs` — a fitness function asserting every paged
  specification's ordering terminates on `Id`, discovering the specs rather than listing them, and guarding
  against a reflection change that matches nothing (the `ExpectedPagedQueryCount` trick `PagedQueryBoundsTests`
  already uses)

**Tests**
- `TasksListSpecificationTests`, `NotesListSpecificationTests`, `ProjectsListSpecificationTests` — every case
  asserting a `DateTimeOffset` bound today, plus the day-window and ordering cases
- `CampaignsListSpecificationTests` — **new**; the campaigns list had no unit coverage
- `NotePersistenceTests`, `CampaignPersistenceTests` — the same bound change, and two new cases proving the
  half-open upper bound translates correctly against a real database
- `tests/Talim.Erp.Web.UnitTests` — **new project**, covering `DateOnlyQueryBinder`

**Docs**
- `backend/docs/API.md` — a `Date-range filters` convention stating the whole-UTC-day semantics once, plus the
  campaigns and projects filter descriptions and their `curl` examples. Tasks and notes are not documented there
  yet; their changes are unarchived

**Not affected**
- **The database.** No column changes, no migration. `DueAt`, `CreatedOnUtc` and `Period` stay timestamps;
  only the *filter input* becomes a date.
- **Writes.** No create/update payload carries these parameters.
- **`overdueOnly`.** It compares against `nowUtc`, a real instant, and a day boundary would be the wrong
  question for it.

**Out of scope**
- **The frontend pickers.** Separate branches. After this lands they can send a plain `YYYY-MM-DD` and delete
  their `toISOString()` bridge, but that is their change.
- **Timezone-aware windows.** If a caller ever needs "today in Riyadh", that is a parameter and a decision this
  change deliberately does not make. UTC days, stated explicitly, until someone needs otherwise.
- **Cursor paging.** A tiebreak makes offset paging *deterministic*, not immune to concurrent inserts. Trading
  offsets for cursors is a different change with a different motivation.
