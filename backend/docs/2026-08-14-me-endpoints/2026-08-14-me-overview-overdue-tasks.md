# Me Overview — Overdue Task List Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:subagent-driven-development. Steps use `- [ ]`. Frontend component tasks (FE-2) also load the `frontend-design` skill for the visual pass.

**Goal:** Surface the current user's OVERDUE tasks by name on the dashboard (not just a count). The backend adds a top-5 `overdueItems` list to the tasks section of `GET /api/srm/me/overview` (mirroring `dueSoon`); the frontend renders an always-visible "Overdue" card and makes the "Due today" card always-visible too, so overdue and today's tasks are both visible.

**Architecture:** Faithful mirror of the existing `dueSoon` slice. Backend: repo returns overdue task rows via `TaskItem.OverdueAsOf`; DTO/response/mapper/handler carry a new `overdueItems` field. Frontend: type + a `useMeDashboard.overdueTasks` computed + a new `MeOverdue.vue` widget; `MeDueToday.vue` switches from hide-when-empty to always-visible with an empty state.

**Spec:** extends `docs/superpowers/specs/2026-08-14-me-overview-design.md` (overdue was previously counts-only by design; this adds the rows, same shape as `dueSoon`).

## Global Constraints

- Additive. `overdueItems` is a NEW field alongside the existing `overdue` count — do not rename or remove `overdue`. Every other existing field/query untouched.
- Backend overdue rows: `TaskItem.OverdueAsOf(nowUtc)`, scoped to the assignee, ordered by `DueAt` ascending (oldest-overdue first), capped at `dueSoonTake` (the existing 5). The count stays `overdue` (full).
- Scope: TASKS only. Projects/campaigns `delayed` stay counts-only for now.
- UTC (backend); the frontend groups "today" by local day (existing `toIsoDate` convention — consistent with the calendar/pins). Overdue rows carry their `dueAt` verbatim; no day-grouping needed for overdue.
- Git is run by the human — no git from controller or subagents. "Hand off for commit" = give the file list + message; the user commits.
- Backend tests: `dotnet test … -p:NuGetAudit=false` on the integration project (pre-existing NU1903). Frontend tests: `pnpm --dir frontend test` runs the whole suite; isolate with `npx vitest run <path>`. Frontend stubs: `vi.mock`/`mockNuxtImport`/`global.stubs` — NEVER `vi.stubGlobal`/`global.components` (they silently no-op here).
- SmartEnum `.Priority.Name`/`.Status.Name` resolved in memory over the truncated list (never in SQL) — same as `dueSoon`.

---

## Task 1: Backend repository — overdue task rows

**Files:**
- Modify: `backend/Services/Talim.Erp.Srm/Application/Contracts/Persistence/MineTaskOverview.cs`
- Modify: `backend/Services/Talim.Erp.Srm/Infrastructure/Repositories/TaskRepository.cs` (`GetMineOverviewAsync`)
- Modify: `backend/tests/Talim.Erp.Srm.Infrastructure.IntegrationTests/MeTaskOverviewPersistenceTests.cs`

**Interfaces produced:** `MineTaskOverview` gains a 6th member `IReadOnlyList<MineTaskDueSoonRow> OverdueItems`.

- [ ] **Step 1: Add the field to the struct.** In `MineTaskOverview.cs`, append `OverdueItems` to the record (keep the existing order, add it last):

```csharp
public sealed record MineTaskOverview(
    int Open,
    int Overdue,
    int Blocked,
    int DueSoonCount,
    IReadOnlyList<MineTaskDueSoonRow> DueSoon,
    IReadOnlyList<MineTaskDueSoonRow> OverdueItems);
```

Update the doc comment to note `Overdue` is the full count and `OverdueItems` the truncated list of overdue rows (mirroring `DueSoonCount`/`DueSoon`).

- [ ] **Step 2: Write the failing integration test.** In `MeTaskOverviewPersistenceTests.cs`, extend the existing `Counts_only_my_tasks_and_surfaces_the_next_due` test (or add a focused test using the same fixture) to seed overdue tasks and assert `OverdueItems`. Seed, in addition to the existing cases:
  - mine, open, due 2 days AGO (overdue) — title "Late A"
  - mine, open, due 5 days AGO (overdue, older) — title "Late B"
  Assert: `result.Overdue == 2` (count, already asserted or add), `result.OverdueItems` has 2 rows ordered oldest-first (`Late B` then `Late A`), each with the real `Priority`/`Status` names. Use the existing `NewTask` helper and the real `TaskItem.Create` signature already in the file. Keep the existing DueSoon assertions green (the new overdue tasks are due in the past, so they do NOT enter `DueSoon`).

- [ ] **Step 3: Run — expect FAIL** (`OverdueItems` doesn't exist / assertion fails):
`dotnet test backend/tests/Talim.Erp.Srm.Infrastructure.IntegrationTests --filter FullyQualifiedName~MeTaskOverviewPersistenceTests -p:NuGetAudit=false`

- [ ] **Step 4: Implement.** In `TaskRepository.GetMineOverviewAsync`, after the `dueSoonRows` block and before the `return`, add the overdue query, then include it in the returned struct:

```csharp
        // The overdue rows, mirroring dueSoon but for work already past its due date. OverdueAsOf is the same
        // aggregate predicate the `overdue` count uses (a top-level Where accepts the Expression directly),
        // oldest-overdue first, capped at the same take. Names resolved in memory over the handful, like dueSoon.
        var overdueRows = await mine
            .Where(TaskItem.OverdueAsOf(nowUtc))
            .OrderBy(t => t.DueAt)
            .Take(dueSoonTake)
            .Select(t => new { t.Id, t.Title, t.DueAt, t.Priority, t.Status })
            .ToListAsync(cancellationToken);

        var overdueItems = overdueRows
            .Select(r => new MineTaskDueSoonRow(r.Id, r.Title, r.DueAt, r.Priority.Name, r.Status.Name))
            .ToList();

        return new MineTaskOverview(openCount, overdue, blocked, dueSoonCount, dueSoonRows, overdueItems);
```

(Delete the old `return new MineTaskOverview(openCount, overdue, blocked, dueSoonCount, dueSoonRows);` — replaced by the line above.)

- [ ] **Step 5: Run — expect PASS.** Same command as Step 3.

- [ ] **Step 6: Hand off for commit.** Files: `MineTaskOverview.cs`, `TaskRepository.cs`, `MeTaskOverviewPersistenceTests.cs`. Message: `feat(srm): me-overview overdue task rows (repository)`

---

## Task 2: Backend DTO / handler / response / mapper / doc

**Files:**
- Modify: `backend/Services/Talim.Erp.Srm/Application/DTOs/MeOverviewDto.cs` (`MeTaskOverviewDto`)
- Modify: `backend/Services/Talim.Erp.Srm/Application/Features/Me/Queries/GetMeTaskOverview/GetMeTaskOverviewQueryHandler.cs`
- Modify: `backend/Shared/Talim.Erp.ApiContracts/Srm/Responses/MeOverviewResponse.cs` (`MeTaskOverviewResponse`)
- Modify: `backend/Services/Talim.Erp.Srm/Application/Features/Me/Mappers/MeOverviewMappers.cs`
- Modify: `backend/tests/Talim.Erp.Srm.Application.UnitTests/MeTaskOverviewHandlerTests.cs`, `MeOverviewEndpointTests.cs`
- Modify: `backend/docs/API.md` ("Get My Overview" tasks bullet)

**Interfaces consumed:** `MineTaskOverview.OverdueItems` (BE-1).
**Interfaces produced:** `MeTaskOverviewDto.OverdueItems`, `MeTaskOverviewResponse.OverdueItems`.

- [ ] **Step 1: DTO.** In `MeOverviewDto.cs`, add `OverdueItems` to `MeTaskOverviewDto` (last member):

```csharp
public sealed record MeTaskOverviewDto(
    int Open,
    int Overdue,
    int Blocked,
    int DueSoonCount,
    IReadOnlyList<MeTaskDueSoonDto> DueSoon,
    IReadOnlyList<MeTaskDueSoonDto> OverdueItems);
```

- [ ] **Step 2: Handler.** In `GetMeTaskOverviewQueryHandler.Handle`, add the `OverdueItems` mapping to the returned DTO (mirror the existing `DueSoon` projection):

```csharp
        return Result<MeTaskOverviewDto>.Success(new MeTaskOverviewDto(
            mine.Open,
            mine.Overdue,
            mine.Blocked,
            mine.DueSoonCount,
            [.. mine.DueSoon.Select(r => new MeTaskDueSoonDto(r.Id, r.Title, r.DueAt, r.Priority, r.Status))],
            [.. mine.OverdueItems.Select(r => new MeTaskDueSoonDto(r.Id, r.Title, r.DueAt, r.Priority, r.Status))]));
```

- [ ] **Step 3: Response.** In `MeOverviewResponse.cs`, add `OverdueItems` to `MeTaskOverviewResponse` (last member), same `IReadOnlyList<MeTaskDueSoonResponse>` type as `DueSoon`.

- [ ] **Step 4: Mapper.** In `MeOverviewMappers.cs`, the private `ToResponse(MeTaskOverviewDto)` currently maps `DueSoon`; add the `OverdueItems` argument mirroring it:

```csharp
    private static MeTaskOverviewResponse ToResponse(MeTaskOverviewDto dto) =>
        new(dto.Open, dto.Overdue, dto.Blocked, dto.DueSoonCount,
            [.. dto.DueSoon.Select(r => new MeTaskDueSoonResponse(r.Id, r.Title, r.DueAt, r.Priority, r.Status))],
            [.. dto.OverdueItems.Select(r => new MeTaskDueSoonResponse(r.Id, r.Title, r.DueAt, r.Priority, r.Status))]);
```

- [ ] **Step 5: Failing tests.** 
  - `MeTaskOverviewHandlerTests.cs`: the `MineTaskOverview` fixture now needs the 6th arg — add a non-empty `OverdueItems` (e.g. one `MineTaskDueSoonRow`), and assert the handler maps it into `result.Value.OverdueItems` (id/title/priority preserved), mirroring the existing DueSoon assertion.
  - `MeOverviewEndpointTests.cs`: the `MeTaskOverviewDto` fixture now needs the 6th arg — add an `OverdueItems` row and assert `ok.Value.Tasks.OverdueItems` carries it.
  Run: `dotnet test backend/tests/Talim.Erp.Srm.Application.UnitTests --filter "FullyQualifiedName~MeTaskOverviewHandlerTests|FullyQualifiedName~MeOverviewEndpointTests"` → expect FAIL (compile error until DTO/response updated, then assertion).

- [ ] **Step 6: Run — expect PASS** after Steps 1-4 compile. Also run the full unit + integration suites to catch any other `MineTaskOverview`/`MeTaskOverviewDto` construction site the compiler flags (the composite handler test, etc. — fix any that fail to construct by adding the new arg):
`dotnet test backend/tests/Talim.Erp.Srm.Application.UnitTests` and `dotnet test backend/tests/Talim.Erp.Srm.Infrastructure.IntegrationTests -p:NuGetAudit=false`

- [ ] **Step 7: Doc.** In `backend/docs/API.md`, the "Get My Overview" `tasks` bullet: add `overdueItems` to the shape `{ open, overdue, blocked, dueSoonCount, dueSoon[], overdueItems[] }` and a line: "`overdueItems` — up to 5 of the caller's overdue tasks (oldest first), `{ id, title, dueAt, priority, status }`; `overdue` remains the full count."

- [ ] **Step 8: Hand off for commit.** Files: the 4 source files + 2 test files + API.md. Message: `feat(srm): me-overview overdue task rows (query, response, doc)`

---

## Task 3: Frontend type + composable

**Files:**
- Modify: `frontend/layers/shared/types/me-overview.ts` (`MeTaskOverview`)
- Modify: `frontend/layers/dashboard/composables/useMeDashboard.ts`
- Modify: `frontend/layers/dashboard/__tests__/useMeDashboard.test.ts`

**Interfaces produced:** `MeTaskOverview.overdueItems: MeTaskDueSoon[]`; `useMeDashboard(...).overdueTasks` (a `DueTodayTask[]`).

- [ ] **Step 1: Type.** In `me-overview.ts`, add `overdueItems` to `MeTaskOverview` (last field), reusing the existing `MeTaskDueSoon` row type:

```ts
export interface MeTaskOverview {
  open: number
  overdue: number
  blocked: number
  dueSoonCount: number
  dueSoon: MeTaskDueSoon[]
  overdueItems: MeTaskDueSoon[]
}
```

- [ ] **Step 2: Failing test.** In `useMeDashboard.test.ts`, extend the fixture's `tasks` with an `overdueItems` array (e.g. one row `{ id: 'o1', title: 'Late A', dueAt: '2026-08-10T09:00:00Z', priority: 'High', status: 'Pending' }`) and add a case asserting `overdueTasks` maps them to `{ id, title, dueAt, priority, status, to: '/tasks' }`, and is `[]` when overview is null. (The existing cases already set `tasks` — add `overdueItems: []` to any inline fixture that constructs `tasks` so it stays type-valid.)
Run: `cd frontend && npx vitest run layers/dashboard/__tests__/useMeDashboard.test.ts` → FAIL.

- [ ] **Step 3: Implement.** In `useMeDashboard.ts`, add an `overdueTasks` computed (reuse the `DueTodayTask` shape — it's a generic per-task row; add a JSDoc noting the reuse) and return it:

```ts
  /**
   * The caller's overdue tasks as rows (names), not just the `tasks.overdue`
   * count. Sourced from `tasks.overdueItems` (top few, oldest-overdue first,
   * provided by the backend). Reuses the `DueTodayTask` row shape — it is a
   * generic per-task row, not specific to "today".
   */
  const overdueTasks = computed<DueTodayTask[]>(() => {
    const o = overview.value
    if (!o) return []
    return o.tasks.overdueItems.map((t) => ({
      id: t.id, title: t.title, dueAt: t.dueAt, priority: t.priority, status: t.status, to: ROUTE.task,
    }))
  })
```

Add `overdueTasks` to the returned object: `return { agenda, pinMap, attention, dueToday, overdueTasks }`.

- [ ] **Step 4: Run — expect PASS.** `cd frontend && npx vitest run layers/dashboard/__tests__/useMeDashboard.test.ts`

- [ ] **Step 5: Hand off for commit.** Files: `me-overview.ts`, `useMeDashboard.ts`, `useMeDashboard.test.ts`. Message: `feat(dashboard): overdue tasks type + composable`

---

## Task 4: MeOverdue widget + always-visible due-today + wiring

**Files:**
- Create: `frontend/layers/dashboard/components/MeOverdue.vue`
- Modify: `frontend/layers/dashboard/components/MeDueToday.vue` (always-visible + empty state)
- Modify: `frontend/layers/dashboard/pages/index.vue` (wire `MeOverdue`)
- Create: `frontend/layers/dashboard/__tests__/MeOverdue.test.ts`
- Modify: `frontend/layers/dashboard/__tests__/MeDueToday.test.ts`, `frontend/layers/dashboard/__tests__/dashboard-page.test.ts`

**Load `frontend-design` for the visual pass.**

**Contracts:**
- `MeOverdue.vue` — props `{ items: DueTodayTask[] }`. An ALWAYS-VISIBLE danger/rose-tinted card (use the `!` override technique on `AppCard`'s base bg/border, exactly like `MeAttentionBand`/`MeDueToday`). Title "Overdue · {n}" with an alert icon. Each row: task title + priority chip (`AppStatusChip`, reuse a local `priorityTone` map like `MeDueToday`) + when it was due (`formatDate(dueAt)`), the row a `NuxtLink :to`. When `items` empty → an `AppEmptyState` (compact) "No overdue tasks" INSIDE the card (the card stays visible — the user asked for overdue to always be visible).
- `MeDueToday.vue` — change from hide-when-empty to ALWAYS-VISIBLE: render the card even when `items` is empty, showing an `AppEmptyState` compact "Nothing due today" in place of the list. Keep the primary tint, header, and rows otherwise unchanged. Update the header comment (it currently says "RENDERS NOTHING when items is empty" — that's no longer true).
- `index.vue` — pull `overdueTasks` from `useMeDashboard(...)` and render `<MeOverdue :items="overdueTasks" />` in the LEFT column at the TOP, directly below `MeAttentionBand` and ABOVE `MeDueToday`. So the top of the left column reads: attention band → overdue (names) → due today → KPIs → due-soon → explore.

- [ ] **Step 1: Failing tests.**
  - `MeOverdue.test.ts` (new): mount with items → renders rows + title "Overdue · N" + priority + link; mount with `[]` → card still present (find the card/header) AND an empty-state "No overdue tasks" shown. Stub `AppCard`/`AppStatusChip`/`AppEmptyState`/`NuxtLink` via `global.stubs`; mock `useAppFormatters` via `vi.mock`. Follow `MeDueToday.test.ts`'s exact stub setup.
  - `MeDueToday.test.ts`: update the empty case — it previously asserted the card renders NOTHING (`w.text()).toBe('')`); now assert the card IS present and shows the "Nothing due today" empty state. Keep the non-empty assertions.
  - `dashboard-page.test.ts`: in the loaded-state test, add a stub for `MeOverdue` and assert `w.find('.MeOverdue').exists()` (mirroring the existing `MeDueToday` assertion).
  Run: `cd frontend && npx vitest run layers/dashboard` → FAIL (MeOverdue missing + MeDueToday empty assertion flips).

- [ ] **Step 2: Implement `MeOverdue.vue`.** Model it on `MeDueToday.vue` but: rose/danger tint (`!border-rose-200 !bg-rose-50 dark:!border-rose-900/50 dark:!bg-rose-950/30`), alert icon (`pi pi-exclamation-triangle`), title "Overdue", always render the `AppCard` (no `v-if` on the root), and an `AppEmptyState` compact "No overdue tasks" when `items.length === 0`. Rows show `formatDate(item.dueAt)` (the date it was due) instead of a time. Priority chip via a local `priorityTone` map (copy from `MeDueToday.vue`). Import `DueTodayTask` from `useMeDashboard`.

- [ ] **Step 3: Implement `MeDueToday.vue` always-visible.** Remove the `v-if="props.items.length"` from the root `AppCard`; inside, render the `<ul>` when `items.length` else an `<AppEmptyState compact icon="pi pi-check-circle" title="Nothing due today" />`. Update the component's header doc comment accordingly.

- [ ] **Step 4: Wire `index.vue`.** Destructure `overdueTasks` from `useMeDashboard(...)`. Add `<MeOverdue :items="overdueTasks" />` in the left column directly below `<MeAttentionBand ...>` and above `<MeDueToday ...>`.

- [ ] **Step 5: Run — expect PASS.** `cd frontend && npx vitest run layers/dashboard --reporter=verbose` (all green) and `npx vue-tsc --noEmit -p .` (clean).

- [ ] **Step 6: Hand off for commit.** Files: `MeOverdue.vue`, `MeDueToday.vue`, `index.vue`, `MeOverdue.test.ts`, `MeDueToday.test.ts`, `dashboard-page.test.ts`. Message: `feat(dashboard): always-visible overdue and due-today task cards`

---

## Manual verification (after FE-2)

- [ ] Run the app. A user with overdue tasks sees the "Overdue · N" card at the top listing them by name (oldest first), and the "Due today" card below. A user with none sees both cards with their empty states ("No overdue tasks" / "Nothing due today") — both always visible.
- [ ] The `overdue` count in the attention band still matches the number of overdue rows (they derive from the same predicate). Dark mode legible.

## Self-Review (plan author)

**Spec coverage:** overdue rows added to `/me/overview` tasks (BE-1 repo, BE-2 contract/doc); frontend type + `overdueTasks` (FE-1); always-visible `MeOverdue` + always-visible `MeDueToday` + wiring (FE-2). Overdue and today's tasks both visible. Projects/campaigns delayed intentionally left as counts. ✓

**Placeholder scan:** concrete edits throughout; the one repo query and each contract field are shown in full or as "mirror DueSoon exactly" against code that exists right beside them. The integration/handler/endpoint tests name their seeds and assertions. ✓

**Type consistency:** `OverdueItems`/`overdueItems` is `MineTaskDueSoonRow`/`MeTaskDueSoonDto`/`MeTaskDueSoonResponse`/`MeTaskDueSoon` — the SAME row types as `DueSoon` at every layer. The composite `MeOverview`/`MeOverviewDto` construction sites gain the new arg (Step BE-2/6 catches any the compiler flags). Frontend `overdueTasks` reuses `DueTodayTask`. ✓
