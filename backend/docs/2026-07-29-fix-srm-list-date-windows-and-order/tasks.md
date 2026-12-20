# Tasks

## 1. The shared day expansion

- [x] 1.1 `Shared/Talim.Erp.SharedKernel/Common/DayWindow.cs` (placed in `Common/` beside `StringExtensions`, the existing home for shared static helpers, rather than a new `Time/` folder for one file) — pure date arithmetic, no EF, no Npgsql, so a
  Domain specification can call it without tripping `Domain_layer_has_no_infrastructure_dependencies`
- [x] 1.2 `StartOfDayUtc(DateOnly day)` → the `DateTimeOffset` at `day 00:00:00 +00:00`
- [x] 1.3 `EndOfDayExclusiveUtc(DateOnly day)` → `StartOfDayUtc(day.AddDays(1))`. Name it for what it is: the
  next boundary, not the last instant. The XML doc states why an inclusive `23:59:59.9999999` bound was
  rejected — the column's stored precision (Postgres microsecond) and the .NET tick differ, so a value between
  them falls outside a window meant to contain it
- [x] 1.4 Nullable convenience overloads (`DateOnly?` → `DateTimeOffset?`) so each spec stays a two-line `if`
  rather than repeating the null dance
- [x] 1.5 `tests/Talim.Erp.SharedKernel.UnitTests/DayWindowTests.cs` — start is midnight UTC; end is the *next*
  day's midnight; a day at a DST boundary in any local zone is unaffected (there is no local zone involved);
  `DateOnly.MaxValue` does not overflow

## 2. Tasks — due window and ordering

- [x] 2.1 `ListTasksEndpoint.cs:45-46` — `Query<DateTimeOffset?>("dueFrom"/"dueTo")` → `Query<DateOnly?>`
- [x] 2.2 `ListTasksQuery.cs:23-24` — `DateTimeOffset? DueFrom/DueTo` → `DateOnly?`
- [x] 2.3 `TasksListSpecification` constructor params `dueFrom`/`dueTo` → `DateOnly?`
- [x] 2.4 `TasksListSpecification.cs:84-92` — `DueAt >= StartOfDayUtc(dueFrom)` and
  `DueAt < EndOfDayExclusiveUtc(dueTo)`. Hoist the expanded instants into locals *before* the lambdas: an
  expression tree capturing a method call would push it into the SQL or fail to translate
- [x] 2.5 `ListTasksQueryHandler.cs:41` — pass-through, verify no coercion was added
- [x] 2.6 `TasksListSpecification.cs:104` — `.OrderBy(t => t.DueAt).ThenBy(t => t.Id)`, with a comment naming
  the reason (due dates collide by design — everything is due end-of-day) and pointing at `paged-query-ordering`
- [x] 2.7 `overdueOnly` and `OverduePredicate(nowUtc)` are untouched — confirm no accidental edit

## 3. Notes — written window

- [x] 3.1 `ListNotesEndpoint.cs:40-41` — `createdFrom`/`createdTo` → `Query<DateOnly?>`
- [x] 3.2 `ListNotesQuery` + handler — parameter types through to the spec
- [x] 3.3 `NotesListSpecification.cs:54-62` — same expansion; update the block comment, which currently reads
  "Both bounds are inclusive" and stops being true
- [x] 3.4 `NotesListSpecification.cs:68-69` — already ends on `Id`; leave it, and keep its comment, which is
  the one that got this right first

## 4. Projects — period window

- [x] 4.1 `ListProjectsEndpoint.cs:38-39` — `from`/`to` → `Query<DateOnly?>`
- [x] 4.2 `ListProjectsQuery` + handler
- [x] 4.3 `ProjectsListSpecification.cs:47-51` — the lower bound keeps its open-ended-project clause
  (`Period.EndDate == null || Period.EndDate >= StartOfDayUtc(from)`); only the instant changes
- [x] 4.4 `ProjectsListSpecification.cs:53-55` — `Period.StartDate < EndOfDayExclusiveUtc(to)`
- [x] 4.5 `ProjectsListSpecification.cs:56` — `.OrderBy(p => p.Code).ThenBy(p => p.Id)`. Comment says the key
  is redundant (`Code` is uniquely indexed, `ProjectConfiguration.cs:26`) and why it is there anyway: the rule
  is enforced by a fitness function that must not have to read persistence configuration to know what is unique

## 5. Campaigns — period window and ordering

- [x] 5.1 `ListCampaignsEndpoint.cs:43-44` — `from`/`to` → `Query<DateOnly?>`
- [x] 5.2 `ListCampaignsQuery` + handler
- [x] 5.3 `CampaignsListSpecification.cs:57-65` — same expansion on both bounds; the overlap semantics in the
  existing comment stay correct and stay
- [x] 5.4 `CampaignsListSpecification.cs:68` — `.OrderBy(c => c.Name).ThenBy(c => c.Id)`. `HasIndex(c => c.Name)`
  at `CampaignConfiguration.cs:48` is **not** unique — name that in the comment, since it is the fact that makes
  this a real bug rather than a precaution

- [x] 5.5 **Scope correction, found by 7.1.** Six specs page, not four — `ContactsListSpecification` and
  `PartnersListSpecification` both order by a non-unique `Name` (`ContactConfiguration.cs:103`,
  `PartnerConfiguration.cs:126`) and had the same defect. Both gained `.ThenBy(x => x.Id)`
- [x] 5.6 **Five activity-log specs too** — campaign, contact, partner, project, task — all ordered by
  `OccurredOnUtc` with no tiebreak. Worst collider in the module: entries written in one transaction share that
  instant exactly. All gained `.ThenByDescending(log => log.Id)`
- [x] 5.7 The ten catalogue list specs are unpaged (no `Skip`/`Take`) and correctly out of scope — no page
  boundary, nothing for a tied row to fall through

## 6. Validation

- [x] 6.1 **It binds null.** Probed against FastEndpoints 8.2.0: `?d=2026-07-29T10:00:00Z` and `?d=garbage`
  both return `200` with the bound as `null` — which for a filter drops it entirely and returns every row,
  worse than the bug being fixed. Added explicit handling: `Shared/Talim.Erp.Web/DateOnlyQueryBinder.cs`
  distinguishes absent / present-but-empty / present-but-unparseable, parses with
  `TryParseExact("yyyy-MM-dd", InvariantCulture)` so a locale-shaped `29/07/2026` cannot bind either, and
  accumulates errors so both malformed bounds are reported at once. Wired into all four list endpoints
- [x] 6.2 Verified: no list validator carries a date rule (all four only bound paging). An inverted window
  stays an empty result rather than an error — existing behaviour, unchanged
- [x] 6.3 **Premise was wrong.** No endpoint in the codebase documents its query parameters (`s.Params` appears
  nowhere), and these are `EndpointWithoutRequest` reading via manual `Query<T>()` calls, so OpenAPI never
  described these parameters as `date-time` either. Nothing to change; recorded rather than silently skipped

## 7. The ordering fitness function

- [x] 7.1 `tests/Talim.Erp.Architecture.Tests/PagedQueryOrderingTests.cs`, modelled on `PagedQueryBoundsTests`
  — its class-level doc explains why the rule cannot be enforced at runtime (a missing `ThenBy` is not an
  error, and produces plausible pages), the same shape as that file's explanation of the fail-open validator
  pipeline
- [x] 7.2 **Changed the discovery rule.** Not "name ends `ListSpecification`" — by whether the built spec
  carries a page window (`Take` set). Paging is what creates the hazard, and the name-based rule would have
  missed the five activity-log specs entirely while sweeping in the ten unpaged catalogue lists. Gotcha found
  by probing: Ardalis.Specification 9.3.1 types `Take`/`Skip` as non-nullable `int` with **-1** as the
  "never set" sentinel, so a null check matches every specification in the assembly
- [x] 7.3 Instantiate each through its constructor with neutral arguments — `null` for reference and nullable
  params, `1` for `int`, `default` for non-nullable value types — so no filter is applied and only the ordering
  is exercised
- [x] 7.4 Read `ISpecification<T>.OrderExpressions`, take the final entry, assert its key selector resolves to
  the member named `Id` (unwrapping the compiler's Convert node so a `Guid` key reads as `Id`). Also asserts a
  paged spec orders at all — offset paging over an unordered query has no defined row order whatsoever
- [x] 7.5 `ExpectedPagedSpecificationCount = 11` guard, matching `PagedQueryBoundsTests.cs:34`. It earned its
  keep immediately: it was the assertion that caught both the -1 sentinel bug and the five unaudited activity
  logs
- [x] 7.6 Confirmed live rather than by reverting: on first run it failed and named every specification still
  missing the key (`CampaignActivityByCampaignIdSpecification`, `ContactsListSpecification`, …). Green at 12/12
  once the ten were fixed

## 8. Tests

- [x] 8.1 `TasksListSpecificationTests` — bounds now `DateOnly`, plus `DueWindow_SingleDay_ReturnsTasksDueAtAnyHourOfIt`
  (the reviewer's regression) and `DueWindow_LowerBoundIncludesItsOwnDayFromTheStart`
- [x] 8.2 `DueWindow_ExcludesTheFirstInstantOfTheFollowingDay` — the half-open upper bound
- [x] 8.3 `NotesListSpecificationTests` — bounds converted. The meaningful window cases live in
  `NotePersistenceTests` instead, where `CreatedOnUtc` is actually stamped by the audit interceptor: added
  `The_upper_bound_includes_notes_written_later_on_its_own_day` and `A_single_day_window_returns_that_day`,
  both against real Postgres, which also proves the SQL translation of the expanded bound
- [x] 8.4 `ProjectsListSpecificationTests` — `ToFilter_IncludesProjectsStartingLaterOnTheBoundsOwnDay` and
  `Ordering_EndsOnIdEvenThoughCodeIsUnique`; the ongoing-project case passes unchanged
- [x] 8.5 `CampaignsListSpecificationTests` — **created**; the campaigns list had no unit coverage at all.
  Covers both bounds' day semantics, the single-day overlap case, the name tiebreak, and the page walk.
  `CampaignPersistenceTests` bounds converted
- [x] 8.6 Page-walk determinism asserted on tasks (`Paging_OverTasksSharingADueDate_...`) and campaigns
  (`Paging_OverRowsSharingAName_...`) — the two worst colliders. The remaining eight paged reads are covered
  structurally by the fitness function, which is the stronger guarantee: it also covers the ninth nobody has
  written yet
- [x] 8.7 **Substituted.** The repo has no HTTP-level harness for SRM endpoints (the integration project is
  persistence-only), so rather than stand one up for two assertions the binder is covered directly by
  `tests/Talim.Erp.Web.UnitTests/DateOnlyQueryBinderTests.cs` (13 cases, real `HttpContext`), and the
  day-window behaviour end-to-end through EF by the two new `NotePersistenceTests` cases against Postgres. The
  400-on-timestamp path was additionally confirmed through a live FastEndpoints host during 6.1

## 9. Documentation

- [x] 9.1 `backend/docs/API.md` — a `Date-range filters` bullet in Conventions stating it once, plus the
  campaigns and projects filter descriptions. Tasks and notes are not in API.md yet (their changes are
  unarchived), and the convention bullet already names their parameters for when they land
- [x] 9.2 Response examples unchanged — no response shape moves. The two `curl` examples that sent
  `from=2026-01-01T00:00:00Z` now send `from=2026-01-01`, since the old form is now a 400
- [x] 9.3 The UTC-day note is in the same Conventions bullet, pointing at `list-date-windows` and `design.md` §3

## 10. Verification

- [x] 10.1 `dotnet build backend/Talim.Erp.slnx` — Build succeeded, 0 warnings, 0 errors
- [x] 10.2 1152 tests green across ten non-integration suites; 131 green in
  `Talim.Erp.Srm.Infrastructure.IntegrationTests` against real Postgres
- [x] 10.3 `openspec validate --strict`
- [x] 10.4 No migration written — no entity or EF configuration was touched, only specifications, queries,
  endpoints, tests and docs
- [x] 10.5 Grep comes back empty — no `DateTimeOffset` date-range filter parameter remains in any Domain spec,
  query or endpoint. Partners and contacts carry no date window (verified)
