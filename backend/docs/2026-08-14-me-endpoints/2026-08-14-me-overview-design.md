# Design — `GET /api/srm/me/overview` (per-user dashboard)

Date: 2026-08-14
Status: Approved for planning
Author: brainstorming session (felipeassis)

## Problem

The home dashboard currently renders `/api/srm/overview` — system-wide statistics
(counts of every partner, campaign, project, task, …). For an individual user this
is mostly noise: it answers "how big is the system", never "what do *I* need to act
on today". We want a sibling endpoint that answers the second question.

## Goal

A new, purely additive endpoint returning what the **current user** should monitor:
their own tasks and their own projects, with the items about to come due surfaced.

Non-goals (deliberately out of scope):

- **Notifications** — live in a separate service (`Talim.Erp.Notifications`), reachable
  from SRM only through `Notifications.Contracts` (enforced by
  `ArchitectureRulesTests.Srm_module_does_not_depend_on_Notifications_internals`). The
  frontend already has `GetUserNotifications`; it composes the bell/unread badge itself.
  Not part of this payload.
- **"My movements" / activity feed** — the existing `GET` interaction feed already
  filters by `?actorUserId=`. The frontend calls it directly for a personal activity
  list, the same way it handles notifications. Not part of this payload.
- **Timezones** — everything is UTC. The "due soon" window is a fixed 7 days so a
  slightly-off local day never turns a correct answer into a wrong one.

## Constraints

- **Production safety:** the endpoint, queries, DTOs and repository methods are all
  new. Nothing touches `/api/srm/overview` or any existing query. No behavioural change
  to anything already shipped.
- **Convention:** mirror the existing composite-overview shape so the two endpoints
  read the same way (one clock read fanned out to sub-queries, per-module DTOs, mapper
  to a wire response).

## Endpoint

```
GET /api/srm/me/overview
```

- Route constant added to `SrmApiRoutes` (e.g. `MeOverview = "/api/srm/me/overview"`).
- Gate: **`SrmPermissions.Access` only.** This is the user's *own* data, so there is
  no `?modules=` selector and no per-section permission gate — both sections always
  appear. (Explicitly chosen over mirroring the overview's per-module gating, to keep
  it simple.)
- Identity: the handler resolves the current user from `ICurrentUserContext.LocalUserId`
  (the `GetUserNotifications` pattern). The query carries no user id on the wire. If
  `LocalUserId` is null (authenticated caller the mirror has not provisioned yet),
  return an **empty dashboard** (zeros, empty lists) — matching
  `GetUserNotificationsQueryHandler`, which makes the same choice so a new user's first
  login never looks broken. Not an error.
- Clock: one `TimeProvider.GetUtcNow()` read in the composite handler, passed down to
  both sub-queries, and returned as `generatedAt` — so both sections describe the same
  instant and the response is self-reproducing (mirrors `GetSrmOverviewQueryHandler`).
- Window: `dueSoon` = `[now, now + 7 days]`, fixed.

## Composite shape

Mirror of `GetSrmOverviewQueryHandler`:

```
GetMeOverviewQuery()                          -> Result<MeOverviewDto>
  ├─ GetMeTaskOverviewQuery(userId, nowUtc)   -> Result<MeTaskOverviewDto>
  └─ GetMeProjectOverviewQuery(userId, nowUtc)-> Result<MeProjectOverviewDto>
```

The two sub-queries are independently dispatchable (and fill the already-scaffolded
`Application/Features/Me/Queries/GetMeTaskOverview` and `.../GetMeOverview` folders).

### DTOs / wire responses

```
MeOverviewDto(
    DateTimeOffset GeneratedAt,
    MeTaskOverviewDto Tasks,
    MeProjectOverviewDto Projects)

MeTaskOverviewDto(
    int Open,            // Status ∈ {Pending, InProgress}
    int Overdue,         // TaskItem.OverdueAsOf(now)
    int Blocked,         // IsBlocked == true (open tasks)
    int DueSoonCount,
    IReadOnlyList<MeTaskDueSoonDto> DueSoon)   // top 5, ordered by DueAt asc

MeTaskDueSoonDto(Guid Id, string Title, DateTimeOffset DueAt, string Priority, string Status)

MeProjectOverviewDto(
    int Total,           // ManagerUserId == me, any status
    int Active,          // Status ∉ {Completed, Rejected, Cancelled}
    int Delayed,         // Project.DelayedAsOf(now)
    int DueSoonCount,
    IReadOnlyList<MeProjectDueSoonDto> DueSoon) // top 5, ordered by EndDate asc

MeProjectDueSoonDto(Guid Id, string Title, DateTimeOffset EndDate, string Status)
```

Wire responses mirror the DTOs (same members). Unlike `/overview`, no member is
optional — both sections always render.

### Section definitions

**Tasks** (scope: `TaskItem.AssigneeUserId == userId`):
- `Open` — status Pending or InProgress.
- `Overdue` — `TaskItem.OverdueAsOf(now)` (reuses the domain predicate; count, list
  filter and per-row flag cannot diverge).
- `Blocked` — `IsBlocked` among open tasks.
- `DueSoon` — open tasks with `DueAt` in `[now, now+7d]` and **not** already overdue,
  ordered by `DueAt` ascending, top 5. `DueSoonCount` is the full matching count.

**Projects** (scope: `Project.ManagerUserId == userId`):
- `Total` — all projects I manage.
- `Active` — non-terminal status (not Completed/Rejected/Cancelled).
- `Delayed` — `Project.DelayedAsOf(now)` (reuses the domain predicate).
- `DueSoon` — projects with `Period.EndDate` in `[now, now+7d]` and non-terminal
  status, ordered by `EndDate` ascending, top 5. `DueSoonCount` is the full count.
  (`IsOngoing` projects have `EndDate == null`, so they never appear here.)

## Repository additions

One bespoke method per aggregate, in the style of the existing `GetStatisticsAsync`
(a single DB round-trip returning a small counts+list struct — not one method per
axis):

- `ITaskRepository.GetMineOverviewAsync(Guid assigneeUserId, DateTimeOffset nowUtc, CancellationToken)`
  → returns a struct: `Open`, `Overdue`, `Blocked`, `DueSoonCount`, and the top-5
  `DueSoon` rows. Reuses `TaskItem.OverdueAsOf(nowUtc)`.
- `IProjectRepository.GetMineOverviewAsync(Guid managerUserId, DateTimeOffset nowUtc, CancellationToken)`
  → returns a struct: `Total`, `Active`, `Delayed`, `DueSoonCount`, and the top-5
  `DueSoon` rows. Reuses `Project.DelayedAsOf(nowUtc)`.

The top-5 constant lives beside the query; `DueSoonCount` is computed independently of
the truncated list so the badge is honest when there are more than five.

## Files (all new — fills scaffolded `Me/` folders)

- `Api/Endpoints/Me/GetMeOverviewEndpoint.cs`
- `Application/Features/Me/Queries/GetMeOverview/{GetMeOverviewQuery,Handler}.cs`
- `Application/Features/Me/Queries/GetMeTaskOverview/{GetMeTaskOverviewQuery,Handler}.cs`
- `Application/Features/Me/Queries/GetMeProjectOverview/{GetMeProjectOverviewQuery,Handler}.cs`
- `Application/Features/Me/Mappers/MeOverviewMappers.cs`
- `Application/DTOs/MeOverviewDto.cs` (+ the section/row DTOs)
- `ApiContracts/Srm/Responses/MeOverviewResponse.cs` (+ section/row responses)
- `SrmApiRoutes` — one route constant
- Repository interface + implementation additions for the two `GetMineOverviewAsync`
  methods (+ their return structs)

## Testing

- **Unit** — each sub-query handler: scoping to the current user, the open/overdue/
  blocked and total/active/delayed counts, the 7-day window boundary, `DueSoonCount`
  vs truncated top-5, empty-user (no tasks/projects) case. Composite handler: single
  clock read fanned to both, null `LocalUserId` → problem.
- **Integration** — the two repository methods against a seeded set: only my rows
  counted, overdue/delayed via the domain predicates, window boundaries (exactly now,
  exactly now+7d), ongoing projects (null EndDate) excluded from due-soon.

## Open questions

None blocking. `Active` for projects is defined here as non-terminal status; revisit
if the product wants "active" to mean specifically `InProgress`.
