# Me Overview (`/api/srm/me/overview`) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a per-user dashboard endpoint that returns the current user's own tasks and projects (with items about to come due), mirroring the existing composite `/api/srm/overview`.

**Architecture:** A composite CQRS query (`GetMeOverviewQuery`) reads the clock and the current user once, then fans out to two independent sub-queries — one for tasks scoped to `AssigneeUserId`, one for projects scoped to `ManagerUserId`. Each sub-query delegates its counting to a single new bespoke repository method (the `GetStatisticsAsync` pattern), reusing the domain predicates `TaskItem.OverdueAsOf` and `Project.DelayedAsOf`. A FastEndpoints endpoint gated on `srm.access` maps the result to a wire response.

**Tech Stack:** .NET 10, FastEndpoints, Mediator (source-gen), EF Core (Npgsql), Ardalis.Result, Ardalis.SmartEnum, xUnit + Moq + FakeTimeProvider, Testcontainers (integration).

**Spec:** `docs/superpowers/specs/2026-08-14-me-overview-design.md`

## Global Constraints

- **UTC only.** One `TimeProvider.GetUtcNow()` read in the composite handler, passed down. The due-soon window is a fixed 7 days.
- **Additive only.** Do not modify `/api/srm/overview`, its query/handler/mapper, or any existing query. Every file below is new except `SrmApiRoutes.cs` (one appended constant) and the two repository interfaces/implementations (appended methods).
- **Gate:** `SrmPermissions.Access` (`"srm.access"`) only. No `?modules=` selector, no per-section permission gate — both sections always render.
- **Null current user is not an error.** When `ICurrentUserContext.LocalUserId` is null (authenticated caller the mirror has not provisioned yet), return an empty dashboard (zeros, empty lists) — the same choice `GetUserNotificationsQueryHandler` makes, and for the same reason: an error would make a new user's first login look broken.
- **Bespoke repository interfaces only** (AGENTS.md rule #4): handlers depend on `ITaskRepository`/`IProjectRepository`, never a raw `IRepository<T>`.
- **Git is run by the human.** Each "Hand off for commit" step means: stop, give the user the staged file list and a commit message; the user runs git. Do NOT invoke git yourself.
- **Constants:** due-soon window = 7 days; due-soon list size = 5. Defined once in `MeOverviewDefaults` (Task 5) and referenced; earlier tasks that need the numbers in tests use literal `7`/`5` and note the source.

---

## File Structure

**Application (`backend/Services/Talim.Erp.Srm/Application`)**
- `Contracts/Persistence/MineTaskOverview.cs` — repo return struct + due-soon row (Task 1)
- `Contracts/Persistence/MineProjectOverview.cs` — repo return struct + due-soon row (Task 3)
- `DTOs/MeOverviewDto.cs` — composite DTO + both section DTOs + both row DTOs (Tasks 2/4/5)
- `Features/Me/Queries/GetMeTaskOverview/GetMeTaskOverviewQuery.cs` + `...Handler.cs` (Task 2)
- `Features/Me/Queries/GetMeProjectOverview/GetMeProjectOverviewQuery.cs` + `...Handler.cs` (Task 4)
- `Features/Me/Queries/GetMeOverview/GetMeOverviewQuery.cs` + `...Handler.cs` + `MeOverviewDefaults.cs` (Task 5)
- `Features/Me/Mappers/MeOverviewMappers.cs` (Task 6)

**Infrastructure (`backend/Services/Talim.Erp.Srm/Infrastructure`)**
- `Repositories/TaskRepository.cs` — append `GetMineOverviewAsync` (Task 1)
- `Repositories/ProjectRepository.cs` — append `GetMineOverviewAsync` (Task 3)
- `Application/Contracts/Persistence/ITaskRepository.cs` — append method (Task 1)
- `Application/Contracts/Persistence/IProjectRepository.cs` — append method (Task 3)

**Contracts (`backend/Shared/Talim.Erp.ApiContracts/Srm`)**
- `Constants/SrmApiRoutes.cs` — append `MeOverview` (Task 6)
- `Responses/MeOverviewResponse.cs` — composite + section + row responses (Task 6)

**Api (`backend/Services/Talim.Erp.Srm/Api`)**
- `Endpoints/Me/GetMeOverviewEndpoint.cs` (Task 6)

**Tests**
- `tests/Talim.Erp.Srm.Infrastructure.IntegrationTests/MeTaskOverviewPersistenceTests.cs` (Task 1)
- `tests/Talim.Erp.Srm.Infrastructure.IntegrationTests/MeProjectOverviewPersistenceTests.cs` (Task 3)
- `tests/Talim.Erp.Srm.Application.UnitTests/MeTaskOverviewHandlerTests.cs` (Task 2)
- `tests/Talim.Erp.Srm.Application.UnitTests/MeProjectOverviewHandlerTests.cs` (Task 4)
- `tests/Talim.Erp.Srm.Application.UnitTests/MeOverviewHandlerTests.cs` (Task 5)
- `tests/Talim.Erp.Srm.Application.UnitTests/MeOverviewEndpointTests.cs` (Task 6)

---

## Task 1: Task section — repository method

**Files:**
- Modify: `backend/Services/Talim.Erp.Srm/Application/Contracts/Persistence/ITaskRepository.cs`
- Create: `backend/Services/Talim.Erp.Srm/Application/Contracts/Persistence/MineTaskOverview.cs`
- Modify: `backend/Services/Talim.Erp.Srm/Infrastructure/Repositories/TaskRepository.cs`
- Test: `tests/Talim.Erp.Srm.Infrastructure.IntegrationTests/MeTaskOverviewPersistenceTests.cs`

**Interfaces:**
- Produces: `record MineTaskOverview(int Open, int Overdue, int Blocked, int DueSoonCount, IReadOnlyList<MineTaskDueSoonRow> DueSoon)`; `record MineTaskDueSoonRow(Guid Id, string Title, DateTimeOffset DueAt, string Priority, string Status)`; `ITaskRepository.GetMineOverviewAsync(Guid assigneeUserId, DateTimeOffset nowUtc, DateTimeOffset dueSoonUntil, int dueSoonTake, CancellationToken)`.

**Scope reference (from spec):** `Open` = Status ∈ {Pending, InProgress}; `Overdue` = `TaskItem.OverdueAsOf(nowUtc)` for my tasks; `Blocked` = open + `IsBlocked`; `DueSoon` = open tasks with `DueAt` in `[nowUtc, dueSoonUntil]` (a `DueAt >= nowUtc` task is by definition not overdue), ordered by `DueAt` asc, top `dueSoonTake`; `DueSoonCount` = full matching count.

- [ ] **Step 1: Define the return struct**

Create `MineTaskOverview.cs`:

```csharp
namespace Talim.Erp.Srm.Application.Contracts.Persistence;

/// <summary>
/// The current user's task dashboard, computed database-side in one call — the scalars plus the top few tasks
/// about to come due. Mirrors the shape of <see cref="TaskStatisticCounts"/> (scalars + a list) but scoped to
/// one assignee. <c>DueSoonCount</c> is the full count of due-soon tasks; <c>DueSoon</c> is the truncated list,
/// so the badge stays honest when there are more than the list shows.
/// </summary>
public sealed record MineTaskOverview(
    int Open,
    int Overdue,
    int Blocked,
    int DueSoonCount,
    IReadOnlyList<MineTaskDueSoonRow> DueSoon);

/// <summary>One about-to-come-due task. <c>Priority</c> and <c>Status</c> are the SmartEnum names, resolved in
/// memory over the truncated list rather than translated in SQL.</summary>
public sealed record MineTaskDueSoonRow(
    Guid Id,
    string Title,
    DateTimeOffset DueAt,
    string Priority,
    string Status);
```

- [ ] **Step 2: Add the interface method**

Append to `ITaskRepository.cs` (inside the interface):

```csharp
    /// <summary>
    /// The current user's task dashboard: how much of their work is open, overdue and blocked, and the next few
    /// items due within the window. Scoped to <paramref name="assigneeUserId"/>. The overdue count reuses
    /// <c>TaskItem.OverdueAsOf</c> so it cannot diverge from the board's; the due-soon list is materialised and
    /// its SmartEnum names resolved in memory, since only a handful of rows come back.
    /// </summary>
    Task<MineTaskOverview> GetMineOverviewAsync(
        Guid assigneeUserId,
        DateTimeOffset nowUtc,
        DateTimeOffset dueSoonUntil,
        int dueSoonTake,
        CancellationToken cancellationToken);
```

- [ ] **Step 3: Write the failing integration test**

Create `MeTaskOverviewPersistenceTests.cs`. Follow the fixture pattern of `TaskStatisticsPersistenceTests.cs` in the same folder (open it to copy the base class / collection attribute / DbContext-seeding helpers used there — reuse them verbatim; do not invent a new fixture).

```csharp
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

// NOTE: match the exact fixture base class / [Collection] attribute that TaskStatisticsPersistenceTests uses.
public class MeTaskOverviewPersistenceTests // : <same base/fixture as TaskStatisticsPersistenceTests>
{
    private static readonly DateTimeOffset Now = new(2026, 8, 14, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid Me = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Other = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid AnyType = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid AnyPartner = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

    // Create a task for `assignee` with the given due date; attach to a partner so RequireExactlyOneOwner holds.
    private static TaskItem NewTask(Guid assignee, DateTimeOffset dueAt) =>
        TaskItem.Create(
            title: "t", dueAt: dueAt, taskTypeId: AnyType, assigneeUserId: assignee,
            priority: TaskItemPriority.Medium, partnerId: AnyPartner,
            campaignId: null, projectId: null, contactId: null, sourceNoteId: null);
    // ^ Adjust to the real TaskItem.Create signature (check Domain/Tasks/Aggregates/TaskItem.cs) — the point is:
    //   assignee + a due date + exactly one owner.

    [Fact]
    public async Task Counts_only_my_tasks_and_surfaces_the_next_due()
    {
        // Arrange: seed via the fixture's DbContext (copy the seeding helper from TaskStatisticsPersistenceTests).
        //   - mine, open, due in 3 days      -> Open + DueSoon
        //   - mine, open, due yesterday      -> Open + Overdue (not DueSoon)
        //   - mine, open, due in 30 days     -> Open only
        //   - other user's task, due in 2d   -> excluded entirely
        // Then: var sut = new TaskRepository(dbContext);
        //       var result = await sut.GetMineOverviewAsync(Me, Now, Now.AddDays(7), 5, CancellationToken.None);

        // Assert (fill after seeding):
        // Assert.Equal(3, result.Open);
        // Assert.Equal(1, result.Overdue);
        // Assert.Equal(1, result.DueSoonCount);
        // Assert.Single(result.DueSoon);
        // Assert.Equal("Medium", result.DueSoon[0].Priority);
    }
}
```

- [ ] **Step 4: Run it to confirm it fails**

Run: `dotnet test backend/tests/Talim.Erp.Srm.Infrastructure.IntegrationTests --filter FullyQualifiedName~MeTaskOverviewPersistenceTests`
Expected: FAIL — `GetMineOverviewAsync` does not exist / test seeding not yet compiled.

- [ ] **Step 5: Implement the repository method**

Append to `TaskRepository.cs` (the class already holds `_dbContext`):

```csharp
    public async Task<MineTaskOverview> GetMineOverviewAsync(
        Guid assigneeUserId,
        DateTimeOffset nowUtc,
        DateTimeOffset dueSoonUntil,
        int dueSoonTake,
        CancellationToken cancellationToken)
    {
        var mine = _dbContext.Tasks.Where(t => t.AssigneeUserId == assigneeUserId);

        // Open = not yet finished. The two live statuses, named from the SmartEnum so a rename cannot leave a
        // stale literal here.
        var open = mine.Where(t =>
            t.Status == TaskItemStatus.Pending || t.Status == TaskItemStatus.InProgress);

        var openCount = await open.CountAsync(cancellationToken);

        // Overdue reuses the aggregate's predicate — CountAsync takes the Expression as-is (it cannot be spliced
        // into a Where inside another query, hence the separate round-trip; the same constraint the task
        // statistics live with).
        var overdue = await mine.CountAsync(TaskItem.OverdueAsOf(nowUtc), cancellationToken);

        var blocked = await open.CountAsync(t => t.IsBlocked, cancellationToken);

        // Due-soon: open, due from now up to the window end. A task with DueAt >= now is not overdue by the
        // overdue rule, so the two lists never overlap. Count over the full match; the list is truncated.
        var dueSoon = open.Where(t => t.DueAt >= nowUtc && t.DueAt <= dueSoonUntil);
        var dueSoonCount = await dueSoon.CountAsync(cancellationToken);

        // Materialise the handful, then read the SmartEnum names in memory — projecting .Priority.Name /
        // .Status.Name in SQL is not reliably translatable, and only `dueSoonTake` rows come back.
        var rows = await dueSoon
            .OrderBy(t => t.DueAt)
            .Take(dueSoonTake)
            .Select(t => new { t.Id, t.Title, t.DueAt, t.Priority, t.Status })
            .ToListAsync(cancellationToken);

        var dueSoonRows = rows
            .Select(r => new MineTaskDueSoonRow(r.Id, r.Title, r.DueAt, r.Priority.Name, r.Status.Name))
            .ToList();

        return new MineTaskOverview(openCount, overdue, blocked, dueSoonCount, dueSoonRows);
    }
```

Add `using Microsoft.EntityFrameworkCore;` and `using Talim.Erp.Srm.Domain.Tasks.Enums;` if not already present (the file already uses both).

- [ ] **Step 6: Run the test to confirm it passes**

Run: `dotnet test backend/tests/Talim.Erp.Srm.Infrastructure.IntegrationTests --filter FullyQualifiedName~MeTaskOverviewPersistenceTests`
Expected: PASS.

- [ ] **Step 7: Hand off for commit**

Staged: `ITaskRepository.cs`, `MineTaskOverview.cs`, `TaskRepository.cs`, `MeTaskOverviewPersistenceTests.cs`.
Message: `feat(srm): task-scoped me-overview repository read`

---

## Task 2: Task section — query, handler, DTO

**Files:**
- Create: `backend/Services/Talim.Erp.Srm/Application/Features/Me/Queries/GetMeTaskOverview/GetMeTaskOverviewQuery.cs`
- Create: `backend/Services/Talim.Erp.Srm/Application/Features/Me/Queries/GetMeTaskOverview/GetMeTaskOverviewQueryHandler.cs`
- Create: `backend/Services/Talim.Erp.Srm/Application/DTOs/MeOverviewDto.cs` (task section + row DTO added now; other members appended in Tasks 4/5)
- Test: `tests/Talim.Erp.Srm.Application.UnitTests/MeTaskOverviewHandlerTests.cs`

**Interfaces:**
- Consumes: `ITaskRepository.GetMineOverviewAsync(...)`, `MineTaskOverview`, `MineTaskDueSoonRow` (Task 1).
- Produces: `record GetMeTaskOverviewQuery(Guid UserId, DateTimeOffset NowUtc, DateTimeOffset DueSoonUntil, int DueSoonTake) : IRequest<Result<MeTaskOverviewDto>>`; `record MeTaskOverviewDto(int Open, int Overdue, int Blocked, int DueSoonCount, IReadOnlyList<MeTaskDueSoonDto> DueSoon)`; `record MeTaskDueSoonDto(Guid Id, string Title, DateTimeOffset DueAt, string Priority, string Status)`.

- [ ] **Step 1: Create the DTO file (task members)**

Create `MeOverviewDto.cs`:

```csharp
namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>The current user's task dashboard. <c>DueSoonCount</c> is the full count; <c>DueSoon</c> the
/// truncated list.</summary>
public sealed record MeTaskOverviewDto(
    int Open,
    int Overdue,
    int Blocked,
    int DueSoonCount,
    IReadOnlyList<MeTaskDueSoonDto> DueSoon);

public sealed record MeTaskDueSoonDto(
    Guid Id,
    string Title,
    DateTimeOffset DueAt,
    string Priority,
    string Status);
```

(The `MeOverviewDto`, `MeProjectOverviewDto`, `MeProjectDueSoonDto` records are appended to this same file in Tasks 4 and 5.)

- [ ] **Step 2: Create the query**

`GetMeTaskOverviewQuery.cs`:

```csharp
using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Me.Queries.GetMeTaskOverview;

/// <summary>
/// The current user's task section. An internal composable: the identity and the instant are resolved once by
/// <c>GetMeOverviewQuery</c> and passed in, the way the overview passes its instant to each module's statistics
/// query. Not exposed as its own endpoint today.
/// </summary>
public sealed record GetMeTaskOverviewQuery(
    Guid UserId,
    DateTimeOffset NowUtc,
    DateTimeOffset DueSoonUntil,
    int DueSoonTake) : IRequest<Result<MeTaskOverviewDto>>;
```

- [ ] **Step 3: Write the failing handler test**

`MeTaskOverviewHandlerTests.cs`:

```csharp
using Ardalis.Result;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Me.Queries.GetMeTaskOverview;

namespace Talim.Erp.Srm.Application.UnitTests;

public class MeTaskOverviewHandlerTests
{
    private static readonly Guid Me = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly DateTimeOffset Now = new(2026, 8, 14, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Maps_repository_result_to_the_dto()
    {
        var repo = new Mock<ITaskRepository>();
        var dueAt = Now.AddDays(2);
        repo
            .Setup(r => r.GetMineOverviewAsync(
                Me, Now, Now.AddDays(7), 5, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MineTaskOverview(
                Open: 4, Overdue: 1, Blocked: 2, DueSoonCount: 1,
                DueSoon: [new MineTaskDueSoonRow(
                    Guid.Parse("11111111-1111-1111-1111-111111111111"), "Call partner", dueAt, "High", "Pending")]));

        var handler = new GetMeTaskOverviewQueryHandler(repo.Object);

        var result = await handler.Handle(
            new GetMeTaskOverviewQuery(Me, Now, Now.AddDays(7), 5), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(4, result.Value.Open);
        Assert.Equal(1, result.Value.Overdue);
        Assert.Equal(2, result.Value.Blocked);
        Assert.Equal(1, result.Value.DueSoonCount);
        var row = Assert.Single(result.Value.DueSoon);
        Assert.Equal("Call partner", row.Title);
        Assert.Equal("High", row.Priority);
        Assert.Equal(dueAt, row.DueAt);
    }
}
```

- [ ] **Step 4: Run it to confirm it fails**

Run: `dotnet test backend/tests/Talim.Erp.Srm.Application.UnitTests --filter FullyQualifiedName~MeTaskOverviewHandlerTests`
Expected: FAIL — `GetMeTaskOverviewQueryHandler` does not exist.

- [ ] **Step 5: Implement the handler**

`GetMeTaskOverviewQueryHandler.cs`:

```csharp
using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Me.Queries.GetMeTaskOverview;

public sealed class GetMeTaskOverviewQueryHandler(ITaskRepository repository)
    : IRequestHandler<GetMeTaskOverviewQuery, Result<MeTaskOverviewDto>>
{
    private readonly ITaskRepository _repository = repository;

    public async ValueTask<Result<MeTaskOverviewDto>> Handle(
        GetMeTaskOverviewQuery request, CancellationToken cancellationToken)
    {
        var mine = await _repository.GetMineOverviewAsync(
            request.UserId, request.NowUtc, request.DueSoonUntil, request.DueSoonTake, cancellationToken);

        return Result<MeTaskOverviewDto>.Success(new MeTaskOverviewDto(
            mine.Open,
            mine.Overdue,
            mine.Blocked,
            mine.DueSoonCount,
            [.. mine.DueSoon.Select(r => new MeTaskDueSoonDto(r.Id, r.Title, r.DueAt, r.Priority, r.Status))]));
    }
}
```

- [ ] **Step 6: Run the test to confirm it passes**

Run: `dotnet test backend/tests/Talim.Erp.Srm.Application.UnitTests --filter FullyQualifiedName~MeTaskOverviewHandlerTests`
Expected: PASS.

- [ ] **Step 7: Hand off for commit**

Staged: `MeOverviewDto.cs`, `GetMeTaskOverviewQuery.cs`, `GetMeTaskOverviewQueryHandler.cs`, `MeTaskOverviewHandlerTests.cs`.
Message: `feat(srm): me-overview task section query`

---

## Task 3: Project section — repository method

**Files:**
- Modify: `backend/Services/Talim.Erp.Srm/Application/Contracts/Persistence/IProjectRepository.cs`
- Create: `backend/Services/Talim.Erp.Srm/Application/Contracts/Persistence/MineProjectOverview.cs`
- Modify: `backend/Services/Talim.Erp.Srm/Infrastructure/Repositories/ProjectRepository.cs`
- Test: `tests/Talim.Erp.Srm.Infrastructure.IntegrationTests/MeProjectOverviewPersistenceTests.cs`

**Interfaces:**
- Produces: `record MineProjectOverview(int Total, int Active, int Delayed, int DueSoonCount, IReadOnlyList<MineProjectDueSoonRow> DueSoon)`; `record MineProjectDueSoonRow(Guid Id, string Title, DateTimeOffset EndDate, string Status)`; `IProjectRepository.GetMineOverviewAsync(Guid managerUserId, DateTimeOffset nowUtc, DateTimeOffset dueSoonUntil, int dueSoonTake, CancellationToken)`.

**Scope reference (from spec):** `Total` = all my projects (any status); `Active` = status ∉ {Completed, Rejected, Cancelled}; `Delayed` = `Project.DelayedAsOf(nowUtc)` (already excludes paused/terminal); `DueSoon` = non-terminal projects with `Period.EndDate` in `[nowUtc, dueSoonUntil]`, ordered by `EndDate` asc, top `dueSoonTake`; ongoing projects (`EndDate == null`) never appear.

- [ ] **Step 1: Define the return struct**

Create `MineProjectOverview.cs`:

```csharp
namespace Talim.Erp.Srm.Application.Contracts.Persistence;

/// <summary>
/// The current user's project dashboard, computed database-side in one call: the scalars plus the next projects
/// to reach their end date. Scoped to one manager. Mirrors <see cref="MineTaskOverview"/>'s shape.
/// </summary>
public sealed record MineProjectOverview(
    int Total,
    int Active,
    int Delayed,
    int DueSoonCount,
    IReadOnlyList<MineProjectDueSoonRow> DueSoon);

/// <summary>One project nearing its end date. <c>Status</c> is the SmartEnum name, resolved in memory over the
/// truncated list.</summary>
public sealed record MineProjectDueSoonRow(
    Guid Id,
    string Title,
    DateTimeOffset EndDate,
    string Status);
```

- [ ] **Step 2: Add the interface method**

Append to `IProjectRepository.cs`:

```csharp
    /// <summary>
    /// The current user's project dashboard: how many they manage, how many are active and how many delayed,
    /// and the next few reaching their end date within the window. Scoped to <paramref name="managerUserId"/>.
    /// The delayed count reuses <c>Project.DelayedAsOf</c>; the due-soon list is materialised and its status
    /// name resolved in memory.
    /// </summary>
    Task<MineProjectOverview> GetMineOverviewAsync(
        Guid managerUserId,
        DateTimeOffset nowUtc,
        DateTimeOffset dueSoonUntil,
        int dueSoonTake,
        CancellationToken cancellationToken);
```

- [ ] **Step 3: Write the failing integration test**

Create `MeProjectOverviewPersistenceTests.cs`, copying the fixture pattern from `ProjectStatisticsPersistenceTests.cs` (same folder — reuse its base class / collection / seeding helpers verbatim).

```csharp
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Projects.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Enums;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

// NOTE: match the exact fixture base class / [Collection] attribute that ProjectStatisticsPersistenceTests uses.
public class MeProjectOverviewPersistenceTests // : <same base/fixture as ProjectStatisticsPersistenceTests>
{
    private static readonly DateTimeOffset Now = new(2026, 8, 14, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid Me = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Other = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    // Build a project managed by `manager`, with the given end date and status. Use the real Project.Create /
    // SetPeriod / status-transition APIs (check Domain/Projects/Aggregates/Project.cs); the point is
    // ManagerUserId + Period.EndDate + a status.

    [Fact]
    public async Task Counts_only_my_projects_and_surfaces_the_next_ending()
    {
        // Arrange (seed via the fixture DbContext):
        //   - mine, InProgress, ends in 4 days   -> Total + Active + DueSoon
        //   - mine, InProgress, ended yesterday  -> Total + Active + Delayed (not DueSoon)
        //   - mine, Completed,  ends in 3 days    -> Total only (terminal: not Active, not DueSoon)
        //   - mine, InProgress, ongoing (no end) -> Total + Active (EndDate null: never DueSoon)
        //   - other manager, ends in 2 days      -> excluded entirely
        // var sut = new ProjectRepository(dbContext);
        // var result = await sut.GetMineOverviewAsync(Me, Now, Now.AddDays(7), 5, CancellationToken.None);

        // Assert.Equal(4, result.Total);
        // Assert.Equal(3, result.Active);
        // Assert.Equal(1, result.Delayed);
        // Assert.Equal(1, result.DueSoonCount);
        // Assert.Single(result.DueSoon);
    }
}
```

- [ ] **Step 4: Run it to confirm it fails**

Run: `dotnet test backend/tests/Talim.Erp.Srm.Infrastructure.IntegrationTests --filter FullyQualifiedName~MeProjectOverviewPersistenceTests`
Expected: FAIL — method missing.

- [ ] **Step 5: Implement the repository method**

Append to `ProjectRepository.cs` (confirm the class exposes `_dbContext` like `TaskRepository`; if it only has the base, add the same written-out constructor holding `_dbContext` that `TaskRepository` uses — see its class comment about CS9107). The projects DbSet is `_dbContext.Projects`.

```csharp
    public async Task<MineProjectOverview> GetMineOverviewAsync(
        Guid managerUserId,
        DateTimeOffset nowUtc,
        DateTimeOffset dueSoonUntil,
        int dueSoonTake,
        CancellationToken cancellationToken)
    {
        var mine = _dbContext.Projects.Where(p => p.ManagerUserId == managerUserId);

        var total = await mine.CountAsync(cancellationToken);

        // Active = not in a terminal status. Named from the SmartEnum so a rename cannot strand a literal.
        var active = await mine.CountAsync(
            p => p.Status != ProjectStatus.Completed
                 && p.Status != ProjectStatus.Rejected
                 && p.Status != ProjectStatus.Cancelled,
            cancellationToken);

        // Delayed reuses the aggregate predicate (which already excludes paused and terminal projects).
        var delayed = await mine.CountAsync(Project.DelayedAsOf(nowUtc), cancellationToken);

        // Due-soon: non-terminal, end date within the window. EndDate is nullable (ongoing projects have none);
        // the `>= nowUtc` bound also keeps already-ended projects out of this list — those are the delayed ones.
        var dueSoon = mine.Where(p =>
            p.Status != ProjectStatus.Completed
            && p.Status != ProjectStatus.Rejected
            && p.Status != ProjectStatus.Cancelled
            && p.Period.EndDate != null
            && p.Period.EndDate >= nowUtc
            && p.Period.EndDate <= dueSoonUntil);

        var dueSoonCount = await dueSoon.CountAsync(cancellationToken);

        var rows = await dueSoon
            .OrderBy(p => p.Period.EndDate)
            .Take(dueSoonTake)
            .Select(p => new { p.Id, p.Title, EndDate = p.Period.EndDate!.Value, p.Status })
            .ToListAsync(cancellationToken);

        var dueSoonRows = rows
            .Select(r => new MineProjectDueSoonRow(r.Id, r.Title, r.EndDate, r.Status.Name))
            .ToList();

        return new MineProjectOverview(total, active, delayed, dueSoonCount, dueSoonRows);
    }
```

Add `using Microsoft.EntityFrameworkCore;` and `using Talim.Erp.Srm.Domain.Projects.Enums;` if absent.

- [ ] **Step 6: Run the test to confirm it passes**

Run: `dotnet test backend/tests/Talim.Erp.Srm.Infrastructure.IntegrationTests --filter FullyQualifiedName~MeProjectOverviewPersistenceTests`
Expected: PASS.

- [ ] **Step 7: Hand off for commit**

Staged: `IProjectRepository.cs`, `MineProjectOverview.cs`, `ProjectRepository.cs`, `MeProjectOverviewPersistenceTests.cs`.
Message: `feat(srm): project-scoped me-overview repository read`

---

## Task 4: Project section — query, handler, DTO

**Files:**
- Create: `backend/Services/Talim.Erp.Srm/Application/Features/Me/Queries/GetMeProjectOverview/GetMeProjectOverviewQuery.cs`
- Create: `backend/Services/Talim.Erp.Srm/Application/Features/Me/Queries/GetMeProjectOverview/GetMeProjectOverviewQueryHandler.cs`
- Modify: `backend/Services/Talim.Erp.Srm/Application/DTOs/MeOverviewDto.cs` (append project section + row DTOs)
- Test: `tests/Talim.Erp.Srm.Application.UnitTests/MeProjectOverviewHandlerTests.cs`

**Interfaces:**
- Consumes: `IProjectRepository.GetMineOverviewAsync(...)`, `MineProjectOverview`, `MineProjectDueSoonRow` (Task 3).
- Produces: `record GetMeProjectOverviewQuery(Guid UserId, DateTimeOffset NowUtc, DateTimeOffset DueSoonUntil, int DueSoonTake) : IRequest<Result<MeProjectOverviewDto>>`; `record MeProjectOverviewDto(int Total, int Active, int Delayed, int DueSoonCount, IReadOnlyList<MeProjectDueSoonDto> DueSoon)`; `record MeProjectDueSoonDto(Guid Id, string Title, DateTimeOffset EndDate, string Status)`.

- [ ] **Step 1: Append the DTOs**

Append to `MeOverviewDto.cs`:

```csharp
/// <summary>The current user's project dashboard. <c>DueSoonCount</c> is the full count; <c>DueSoon</c> the
/// truncated list.</summary>
public sealed record MeProjectOverviewDto(
    int Total,
    int Active,
    int Delayed,
    int DueSoonCount,
    IReadOnlyList<MeProjectDueSoonDto> DueSoon);

public sealed record MeProjectDueSoonDto(
    Guid Id,
    string Title,
    DateTimeOffset EndDate,
    string Status);
```

- [ ] **Step 2: Create the query**

`GetMeProjectOverviewQuery.cs`:

```csharp
using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Me.Queries.GetMeProjectOverview;

/// <summary>
/// The current user's project section. An internal composable, like <c>GetMeTaskOverviewQuery</c>: identity and
/// instant come from <c>GetMeOverviewQuery</c>.
/// </summary>
public sealed record GetMeProjectOverviewQuery(
    Guid UserId,
    DateTimeOffset NowUtc,
    DateTimeOffset DueSoonUntil,
    int DueSoonTake) : IRequest<Result<MeProjectOverviewDto>>;
```

- [ ] **Step 3: Write the failing handler test**

`MeProjectOverviewHandlerTests.cs`:

```csharp
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Me.Queries.GetMeProjectOverview;

namespace Talim.Erp.Srm.Application.UnitTests;

public class MeProjectOverviewHandlerTests
{
    private static readonly Guid Me = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly DateTimeOffset Now = new(2026, 8, 14, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Maps_repository_result_to_the_dto()
    {
        var repo = new Mock<IProjectRepository>();
        var endDate = Now.AddDays(5);
        repo
            .Setup(r => r.GetMineOverviewAsync(
                Me, Now, Now.AddDays(7), 5, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MineProjectOverview(
                Total: 6, Active: 4, Delayed: 2, DueSoonCount: 1,
                DueSoon: [new MineProjectDueSoonRow(
                    Guid.Parse("22222222-2222-2222-2222-222222222222"), "Water wells", endDate, "InProgress")]));

        var handler = new GetMeProjectOverviewQueryHandler(repo.Object);

        var result = await handler.Handle(
            new GetMeProjectOverviewQuery(Me, Now, Now.AddDays(7), 5), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(6, result.Value.Total);
        Assert.Equal(4, result.Value.Active);
        Assert.Equal(2, result.Value.Delayed);
        var row = Assert.Single(result.Value.DueSoon);
        Assert.Equal("Water wells", row.Title);
        Assert.Equal(endDate, row.EndDate);
        Assert.Equal("InProgress", row.Status);
    }
}
```

- [ ] **Step 4: Run it to confirm it fails**

Run: `dotnet test backend/tests/Talim.Erp.Srm.Application.UnitTests --filter FullyQualifiedName~MeProjectOverviewHandlerTests`
Expected: FAIL — handler missing.

- [ ] **Step 5: Implement the handler**

`GetMeProjectOverviewQueryHandler.cs`:

```csharp
using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Me.Queries.GetMeProjectOverview;

public sealed class GetMeProjectOverviewQueryHandler(IProjectRepository repository)
    : IRequestHandler<GetMeProjectOverviewQuery, Result<MeProjectOverviewDto>>
{
    private readonly IProjectRepository _repository = repository;

    public async ValueTask<Result<MeProjectOverviewDto>> Handle(
        GetMeProjectOverviewQuery request, CancellationToken cancellationToken)
    {
        var mine = await _repository.GetMineOverviewAsync(
            request.UserId, request.NowUtc, request.DueSoonUntil, request.DueSoonTake, cancellationToken);

        return Result<MeProjectOverviewDto>.Success(new MeProjectOverviewDto(
            mine.Total,
            mine.Active,
            mine.Delayed,
            mine.DueSoonCount,
            [.. mine.DueSoon.Select(r => new MeProjectDueSoonDto(r.Id, r.Title, r.EndDate, r.Status))]));
    }
}
```

- [ ] **Step 6: Run the test to confirm it passes**

Run: `dotnet test backend/tests/Talim.Erp.Srm.Application.UnitTests --filter FullyQualifiedName~MeProjectOverviewHandlerTests`
Expected: PASS.

- [ ] **Step 7: Hand off for commit**

Staged: `MeOverviewDto.cs`, `GetMeProjectOverviewQuery.cs`, `GetMeProjectOverviewQueryHandler.cs`, `MeProjectOverviewHandlerTests.cs`.
Message: `feat(srm): me-overview project section query`

---

## Task 5: Composite query + handler

**Files:**
- Create: `backend/Services/Talim.Erp.Srm/Application/Features/Me/Queries/GetMeOverview/MeOverviewDefaults.cs`
- Create: `backend/Services/Talim.Erp.Srm/Application/Features/Me/Queries/GetMeOverview/GetMeOverviewQuery.cs`
- Create: `backend/Services/Talim.Erp.Srm/Application/Features/Me/Queries/GetMeOverview/GetMeOverviewQueryHandler.cs`
- Modify: `backend/Services/Talim.Erp.Srm/Application/DTOs/MeOverviewDto.cs` (append composite DTO)
- Test: `tests/Talim.Erp.Srm.Application.UnitTests/MeOverviewHandlerTests.cs`

**Interfaces:**
- Consumes: `GetMeTaskOverviewQuery` → `MeTaskOverviewDto` (Task 2); `GetMeProjectOverviewQuery` → `MeProjectOverviewDto` (Task 4); `ICurrentUserContext.LocalUserId`; `TimeProvider`.
- Produces: `record GetMeOverviewQuery() : IRequest<Result<MeOverviewDto>>`; `record MeOverviewDto(DateTimeOffset GeneratedAt, MeTaskOverviewDto Tasks, MeProjectOverviewDto Projects)`; `static class MeOverviewDefaults { const int DueSoonWindowDays = 7; const int DueSoonTake = 5; }`.

- [ ] **Step 1: Append the composite DTO**

Append to `MeOverviewDto.cs`:

```csharp
/// <summary>
/// The current user's home dashboard: their task section and their project section, and the instant both were
/// computed against. Unlike <c>SrmOverviewDto</c> no member is optional — both sections always render, because
/// the endpoint gates on <c>srm.access</c> alone and returns the caller's own data.
/// </summary>
public sealed record MeOverviewDto(
    DateTimeOffset GeneratedAt,
    MeTaskOverviewDto Tasks,
    MeProjectOverviewDto Projects);
```

- [ ] **Step 2: Create the defaults**

`MeOverviewDefaults.cs`:

```csharp
namespace Talim.Erp.Srm.Application.Features.Me.Queries.GetMeOverview;

/// <summary>The dashboard's fixed windows. Seven days is the due-soon horizon for both sections; five is the
/// per-section list size. One place, so the two sections cannot drift.</summary>
public static class MeOverviewDefaults
{
    public const int DueSoonWindowDays = 7;
    public const int DueSoonTake = 5;
}
```

- [ ] **Step 3: Create the query**

`GetMeOverviewQuery.cs`:

```csharp
using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Me.Queries.GetMeOverview;

/// <summary>
/// The composite personal dashboard. Carries nothing on the wire: the handler resolves the current user from
/// <c>ICurrentUserContext</c> and reads the clock once, the way the notifications inbox query does. An
/// unprovisioned caller (no local user yet) yields an empty dashboard, not an error.
/// </summary>
public sealed record GetMeOverviewQuery : IRequest<Result<MeOverviewDto>>;
```

- [ ] **Step 4: Write the failing handler test**

`MeOverviewHandlerTests.cs`. Mock `IMediator` so the two sub-queries return known section DTOs, and assert (a) one clock instant surfaces as `GeneratedAt`, (b) the sub-queries receive `NowUtc` and `DueSoonUntil = now + 7d`, (c) a null `LocalUserId` yields an empty dashboard without dispatching.

```csharp
using Ardalis.Result;
using Mediator;
using Microsoft.Extensions.Time.Testing;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Me.Queries.GetMeOverview;
using Talim.Erp.Srm.Application.Features.Me.Queries.GetMeTaskOverview;
using Talim.Erp.Srm.Application.Features.Me.Queries.GetMeProjectOverview;

namespace Talim.Erp.Srm.Application.UnitTests;

public class MeOverviewHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 14, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Me = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private static readonly MeTaskOverviewDto Tasks = new(4, 1, 2, 1, []);
    private static readonly MeProjectOverviewDto Projects = new(6, 4, 2, 1, []);

    private static Mock<ICurrentUserContext> User(Guid? id)
    {
        var mock = new Mock<ICurrentUserContext>();
        mock.SetupGet(u => u.LocalUserId).Returns(id);
        return mock;
    }

    private static Mock<IMediator> SubQueries()
    {
        var mock = new Mock<IMediator>();
        mock.Setup(m => m.Send(It.IsAny<GetMeTaskOverviewQuery>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.FromResult(Result<MeTaskOverviewDto>.Success(Tasks)));
        mock.Setup(m => m.Send(It.IsAny<GetMeProjectOverviewQuery>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.FromResult(Result<MeProjectOverviewDto>.Success(Projects)));
        return mock;
    }

    [Fact]
    public async Task Composes_both_sections_against_one_instant()
    {
        var mediator = SubQueries();
        var handler = new GetMeOverviewQueryHandler(
            mediator.Object, new FakeTimeProvider(Now), User(Me).Object);

        var result = await handler.Handle(new GetMeOverviewQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(Now, result.Value.GeneratedAt);
        Assert.Equal(4, result.Value.Tasks.Open);
        Assert.Equal(6, result.Value.Projects.Total);

        // Both sub-queries carried the same instant and a +7d window.
        mediator.Verify(m => m.Send(
            It.Is<GetMeTaskOverviewQuery>(q =>
                q.UserId == Me && q.NowUtc == Now && q.DueSoonUntil == Now.AddDays(7) && q.DueSoonTake == 5),
            It.IsAny<CancellationToken>()), Times.Once);
        mediator.Verify(m => m.Send(
            It.Is<GetMeProjectOverviewQuery>(q =>
                q.UserId == Me && q.NowUtc == Now && q.DueSoonUntil == Now.AddDays(7) && q.DueSoonTake == 5),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Unprovisioned_user_gets_an_empty_dashboard()
    {
        var mediator = SubQueries();
        var handler = new GetMeOverviewQueryHandler(
            mediator.Object, new FakeTimeProvider(Now), User(null).Object);

        var result = await handler.Handle(new GetMeOverviewQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value.Tasks.Open);
        Assert.Empty(result.Value.Tasks.DueSoon);
        Assert.Equal(0, result.Value.Projects.Total);
        Assert.Empty(result.Value.Projects.DueSoon);
        mediator.Verify(m => m.Send(It.IsAny<IRequest<Result<MeTaskOverviewDto>>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }
}
```

> Note: `FakeTimeProvider` lives in `Microsoft.Extensions.Time.Testing`; `Moq` (`Mock`, `It`) and xUnit are provided by the test project's global usings (the existing handler tests reference neither explicitly). If the build complains, add the usings shown here.

- [ ] **Step 5: Run it to confirm it fails**

Run: `dotnet test backend/tests/Talim.Erp.Srm.Application.UnitTests --filter FullyQualifiedName~MeOverviewHandlerTests`
Expected: FAIL — `GetMeOverviewQueryHandler` missing.

- [ ] **Step 6: Implement the handler**

`GetMeOverviewQueryHandler.cs`:

```csharp
using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Me.Queries.GetMeProjectOverview;
using Talim.Erp.Srm.Application.Features.Me.Queries.GetMeTaskOverview;

namespace Talim.Erp.Srm.Application.Features.Me.Queries.GetMeOverview;

/// <summary>
/// Reads the clock and the current user once, then fans out to the two sections — the shape
/// <c>GetSrmOverviewQueryHandler</c> uses for the system overview, here with one instant and one user id passed
/// to both. Sequential dispatch: EF's DbContext is not thread-safe, and this is the least latency-sensitive
/// endpoint. A null current user is a provisioning state, not a fault, so it returns an empty dashboard.
/// </summary>
public sealed class GetMeOverviewQueryHandler(
    IMediator mediator, TimeProvider timeProvider, ICurrentUserContext currentUser)
    : IRequestHandler<GetMeOverviewQuery, Result<MeOverviewDto>>
{
    private readonly IMediator _mediator = mediator;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ICurrentUserContext _currentUser = currentUser;

    public async ValueTask<Result<MeOverviewDto>> Handle(
        GetMeOverviewQuery request, CancellationToken cancellationToken)
    {
        var generatedAt = _timeProvider.GetUtcNow();

        // No local user yet — an authenticated caller the mirror has not provisioned. An empty dashboard is the
        // truth about how much of their work exists, and beats making a first login look broken.
        if (_currentUser.LocalUserId is not { } userId)
        {
            return Result<MeOverviewDto>.Success(Empty(generatedAt));
        }

        var dueSoonUntil = generatedAt.AddDays(MeOverviewDefaults.DueSoonWindowDays);

        var tasks = await _mediator.Send(
            new GetMeTaskOverviewQuery(userId, generatedAt, dueSoonUntil, MeOverviewDefaults.DueSoonTake),
            cancellationToken);
        var projects = await _mediator.Send(
            new GetMeProjectOverviewQuery(userId, generatedAt, dueSoonUntil, MeOverviewDefaults.DueSoonTake),
            cancellationToken);

        return Result<MeOverviewDto>.Success(new MeOverviewDto(generatedAt, tasks.Value, projects.Value));
    }

    private static MeOverviewDto Empty(DateTimeOffset generatedAt) =>
        new(generatedAt,
            new MeTaskOverviewDto(0, 0, 0, 0, []),
            new MeProjectOverviewDto(0, 0, 0, 0, []));
}
```

- [ ] **Step 7: Run the tests to confirm they pass**

Run: `dotnet test backend/tests/Talim.Erp.Srm.Application.UnitTests --filter FullyQualifiedName~MeOverviewHandlerTests`
Expected: PASS (both facts).

- [ ] **Step 8: Hand off for commit**

Staged: `MeOverviewDto.cs`, `MeOverviewDefaults.cs`, `GetMeOverviewQuery.cs`, `GetMeOverviewQueryHandler.cs`, `MeOverviewHandlerTests.cs`.
Message: `feat(srm): me-overview composite query`

---

## Task 6: Wire response, mapper, route, endpoint

**Files:**
- Create: `backend/Shared/Talim.Erp.ApiContracts/Srm/Responses/MeOverviewResponse.cs`
- Modify: `backend/Shared/Talim.Erp.ApiContracts/Srm/Constants/SrmApiRoutes.cs` (append constant)
- Create: `backend/Services/Talim.Erp.Srm/Application/Features/Me/Mappers/MeOverviewMappers.cs`
- Create: `backend/Services/Talim.Erp.Srm/Api/Endpoints/Me/GetMeOverviewEndpoint.cs`
- Test: `tests/Talim.Erp.Srm.Application.UnitTests/MeOverviewEndpointTests.cs`

**Interfaces:**
- Consumes: `GetMeOverviewQuery` → `MeOverviewDto` and its section/row DTOs (Task 5); `SrmPermissions.Access`; `PermissionPolicy.For`.
- Produces: `MeOverviewResponse` + section/row responses; `SrmApiRoutes.MeOverview`; `MeOverviewMappers.ToResponse(MeOverviewDto)`; endpoint at `GET /api/srm/me/overview`.

- [ ] **Step 1: Add the route constant**

Append to `SrmApiRoutes.cs` (beside `Overview`):

```csharp
    /// <summary>The current user's personal dashboard — their own tasks and projects. Sibling of
    /// <see cref="Overview"/>, which is system-wide.</summary>
    public const string MeOverview = $"{Base}/me/overview";
```

- [ ] **Step 2: Create the wire response**

`MeOverviewResponse.cs`:

```csharp
namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>
/// The current user's home dashboard. Both sections always present (the endpoint gates on <c>srm.access</c> and
/// returns the caller's own data); <c>generatedAt</c> is the instant both were counted against, and the instant
/// the due-soon windows were measured from.
/// </summary>
public sealed record MeOverviewResponse(
    DateTimeOffset GeneratedAt,
    MeTaskOverviewResponse Tasks,
    MeProjectOverviewResponse Projects);

public sealed record MeTaskOverviewResponse(
    int Open,
    int Overdue,
    int Blocked,
    int DueSoonCount,
    IReadOnlyList<MeTaskDueSoonResponse> DueSoon);

public sealed record MeTaskDueSoonResponse(
    Guid Id,
    string Title,
    DateTimeOffset DueAt,
    string Priority,
    string Status);

public sealed record MeProjectOverviewResponse(
    int Total,
    int Active,
    int Delayed,
    int DueSoonCount,
    IReadOnlyList<MeProjectDueSoonResponse> DueSoon);

public sealed record MeProjectDueSoonResponse(
    Guid Id,
    string Title,
    DateTimeOffset EndDate,
    string Status);
```

- [ ] **Step 3: Create the mapper**

`MeOverviewMappers.cs`:

```csharp
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Me.Mappers;

/// <summary>DTO → wire mapping for the personal dashboard. A straight structural copy — the DTOs already carry
/// the SmartEnum names as strings, so nothing is resolved here.</summary>
public static class MeOverviewMappers
{
    public static MeOverviewResponse ToResponse(MeOverviewDto dto) =>
        new(dto.GeneratedAt, ToResponse(dto.Tasks), ToResponse(dto.Projects));

    private static MeTaskOverviewResponse ToResponse(MeTaskOverviewDto dto) =>
        new(dto.Open, dto.Overdue, dto.Blocked, dto.DueSoonCount,
            [.. dto.DueSoon.Select(r => new MeTaskDueSoonResponse(r.Id, r.Title, r.DueAt, r.Priority, r.Status))]);

    private static MeProjectOverviewResponse ToResponse(MeProjectOverviewDto dto) =>
        new(dto.Total, dto.Active, dto.Delayed, dto.DueSoonCount,
            [.. dto.DueSoon.Select(r => new MeProjectDueSoonResponse(r.Id, r.Title, r.EndDate, r.Status))]);
}
```

- [ ] **Step 4: Write the failing endpoint test**

`MeOverviewEndpointTests.cs`, following `TaskStatisticsEndpointTests` (drives the real endpoint through `Factory.Create`, no HTTP):

```csharp
using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Api.Endpoints.Me;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.UnitTests;

public class MeOverviewEndpointTests
{
    private static readonly DateTimeOffset GeneratedAt = new(2026, 8, 14, 9, 0, 0, TimeSpan.Zero);

    private static readonly MeOverviewDto Overview = new(
        GeneratedAt,
        new MeTaskOverviewDto(4, 1, 2, 1,
            [new MeTaskDueSoonDto(
                Guid.Parse("11111111-1111-1111-1111-111111111111"),
                "Call partner", GeneratedAt.AddDays(2), "High", "Pending")]),
        new MeProjectOverviewDto(6, 4, 2, 1,
            [new MeProjectDueSoonDto(
                Guid.Parse("22222222-2222-2222-2222-222222222222"),
                "Water wells", GeneratedAt.AddDays(5), "InProgress")]));

    private static Mock<IMediator> Mediator()
    {
        var mock = new Mock<IMediator>();
        mock.Setup(m => m.Send(
                It.IsAny<IRequest<Result<MeOverviewDto>>>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.FromResult(Result<MeOverviewDto>.Success(Overview)));
        return mock;
    }

    [Fact]
    public async Task Returns_both_sections()
    {
        var endpoint = Factory.Create<GetMeOverviewEndpoint>(Mediator().Object);

        var result = await endpoint.ExecuteAsync(CancellationToken.None);

        var ok = Assert.IsType<Ok<MeOverviewResponse>>(result.Result);
        Assert.NotNull(ok.Value);
        Assert.Equal(GeneratedAt, ok.Value.GeneratedAt);
        Assert.Equal(4, ok.Value.Tasks.Open);
        Assert.Equal(6, ok.Value.Projects.Total);
        Assert.Equal("Call partner", Assert.Single(ok.Value.Tasks.DueSoon).Title);
        Assert.Equal("Water wells", Assert.Single(ok.Value.Projects.DueSoon).Title);
    }
}
```

- [ ] **Step 5: Run it to confirm it fails**

Run: `dotnet test backend/tests/Talim.Erp.Srm.Application.UnitTests --filter FullyQualifiedName~MeOverviewEndpointTests`
Expected: FAIL — `GetMeOverviewEndpoint` missing.

- [ ] **Step 6: Implement the endpoint**

`GetMeOverviewEndpoint.cs`:

```csharp
using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Application.Features.Me.Mappers;
using Talim.Erp.Srm.Application.Features.Me.Queries.GetMeOverview;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Me;

/// <summary>
/// The current user's home dashboard: their own tasks and projects, with the items about to come due. Sibling of
/// the system-wide <c>GetSrmOverviewEndpoint</c>, but scoped to the caller — so it gates on <c>srm.access</c>
/// alone, takes no query, and always returns both sections. The user is resolved inside the query from the
/// request's identity; an unprovisioned caller gets an empty dashboard, not an error.
/// </summary>
public sealed class GetMeOverviewEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<MeOverviewResponse>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(SrmApiRoutes.MeOverview);
        Policies(PermissionPolicy.For(SrmPermissions.Access));
        Tags("Overview");
        Summary(s => s.Summary =
            "The current user's home dashboard: their own tasks (open, overdue, blocked, and the next few due "
            + "within 7 days) and their own projects (total, active, delayed, and the next few ending within 7 "
            + "days). Scoped to the caller — takes no parameters and returns both sections. Requires srm.access. "
            + "generatedAt is the instant both sections were counted against and the due-soon windows measured "
            + "from. All times UTC.");
    }

    public override async Task<Results<Ok<MeOverviewResponse>, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        var result = await _mediator.Send(new GetMeOverviewQuery(), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(MeOverviewMappers.ToResponse(result.Value)),
            _ => result.ToProblem(),
        };
    }
}
```

- [ ] **Step 7: Run the endpoint test to confirm it passes**

Run: `dotnet test backend/tests/Talim.Erp.Srm.Application.UnitTests --filter FullyQualifiedName~MeOverviewEndpointTests`
Expected: PASS.

- [ ] **Step 8: Build and run the full SRM test suites**

Run: `dotnet test backend/tests/Talim.Erp.Srm.Application.UnitTests` and `dotnet test backend/tests/Talim.Erp.Srm.Infrastructure.IntegrationTests`
Expected: PASS. Confirms the new route/endpoint compile and nothing existing regressed. (FastEndpoints auto-discovers the endpoint by assembly scan — no manual registration.)

- [ ] **Step 9: Hand off for commit**

Staged: `SrmApiRoutes.cs`, `MeOverviewResponse.cs`, `MeOverviewMappers.cs`, `GetMeOverviewEndpoint.cs`, `MeOverviewEndpointTests.cs`.
Message: `feat(srm): me-overview endpoint at /api/srm/me/overview`

---

## Manual verification (after Task 6)

- [ ] Run the API (Aspire AppHost). Authenticated as a user with `srm.access` who is the assignee of some tasks and the manager of some projects, `GET /api/srm/me/overview` returns both sections with plausible counts and a `generatedAt` in UTC.
- [ ] A user with `srm.access` but no assigned tasks/managed projects gets zeros and empty lists (not an error).
- [ ] `docs/API.md` — add the endpoint if that doc enumerates SRM routes (check whether `/api/srm/overview` is listed there; match its format).

---

## Self-Review (completed by plan author)

**Spec coverage:**
- Endpoint `GET /api/srm/me/overview`, `srm.access` gate, no `?modules=` → Task 6. ✓
- Identity via `ICurrentUserContext.LocalUserId`, null → empty dashboard → Task 5 (note: spec said "problem"; changed to empty-success to match `GetUserNotificationsQueryHandler` convention — see Global Constraints). ✓
- One clock read fanned to both sections, `generatedAt` returned → Task 5. ✓
- Fixed 7-day window → `MeOverviewDefaults`, Task 5; boundary tested in Tasks 1/3. ✓
- Tasks section (Open/Overdue/Blocked/DueSoonCount + top-5 DueSoon, `AssigneeUserId` scope, `OverdueAsOf`) → Tasks 1–2. ✓
- Projects section (Total/Active/Delayed/DueSoonCount + top-5 DueSoon, `ManagerUserId` scope, `DelayedAsOf`, ongoing excluded) → Tasks 3–4. ✓
- One bespoke repo method per aggregate, `GetStatisticsAsync` style, DueSoonCount vs truncated list → Tasks 1/3. ✓
- Notifications & movements out of scope → not implemented (correct). ✓
- Additive, production-safe → Global Constraints; only append-only edits to shared files. ✓

**Placeholder scan:** No TBD/TODO in code steps. Two integration tests (Tasks 1, 3) leave the seeding body as guided commented steps because the exact `TaskItem.Create`/`Project.Create` signatures and the fixture base class must be read from the repo at implementation time — the assertions, scoping cases, and boundary values are all specified. This is a deliberate, bounded lookup, not a vague placeholder.

**Type consistency:** `GetMineOverviewAsync(Guid, DateTimeOffset nowUtc, DateTimeOffset dueSoonUntil, int dueSoonTake, CancellationToken)` used identically in Tasks 1/2 (task) and 3/4 (project). `MineTaskOverview`/`MineProjectOverview` field names match between struct definition, handler mapping, and tests. `MeOverviewDefaults.DueSoonTake = 5` / `DueSoonWindowDays = 7` match the literal `5`/`7` asserted in the Task 5 test. Sub-query records `(Guid UserId, DateTimeOffset NowUtc, DateTimeOffset DueSoonUntil, int DueSoonTake)` identical in Tasks 2 and 4.
