# Me Overview — Campaigns Section Implementation Plan (addendum)

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:subagent-driven-development. Steps use `- [ ]`.

**Goal:** Add a third section — Campaigns — to `GET /api/srm/me/overview`, scoped to campaigns the caller manages (`ManagerUserId`), mirroring the existing Projects section.

**Architecture:** Same shape as the Projects section: a bespoke `ICampaignRepository.GetMineOverviewAsync` (one DB round-trip → counts + top-5 due-soon), a `GetMeCampaignOverviewQuery` + handler, section DTOs, and wiring into the composite `GetMeOverviewQuery` + endpoint response + mapper.

**Spec:** `docs/superpowers/specs/2026-08-14-me-overview-design.md` (extends it — the Campaigns section is the same pattern as Projects).

## Global Constraints

- UTC only; fixed 7-day due-soon window; one clock read in the composite (already in place). Reuse the existing `MeOverviewDefaults` (`DueSoonWindowDays = 7`, `DueSoonTake = 5`).
- Additive to the FEATURE (feature is uncommitted; these tasks may modify the feature's own files — the composite query/handler, `MeOverviewDto.cs`, `MeOverviewResponse.cs`, `MeOverviewMappers.cs`, and the composite/endpoint tests). Do NOT touch `/api/srm/overview` or anything outside the me-overview feature.
- Bespoke repository interface (`ICampaignRepository`).
- Git is run by the human — do NOT run any git command or commit.
- Integration test project runs need `-p:NuGetAudit=false` (pre-existing NU1903).
- Tests use a per-file private nested `FakeTimeProvider : TimeProvider` — NOT the `Microsoft.Extensions.TimeProvider.Testing` package. Never add that package or edit `Directory.Packages.props`.

## Campaign facts (verified — differ from Project)

- Aggregate uses **`Name`** (not `Title`). `Domain/Campaigns/Aggregates/Campaign.cs:33`.
- `ManagerUserId` (`Guid?`) at `Campaign.cs:47`; set via `SetManager(Guid? managerUserId, DateTimeOffset nowUtc)` (`Campaign.cs:109`).
- `Period` is `CampaignPeriod` with **non-nullable** `EndDate` (`DateTimeOffset EndDate`, `CampaignPeriod.cs:24`) — every campaign has an end date; there is NO "ongoing/null" case.
- `CampaignStatus`: `Draft, Planned, Active, Completed, Archived` (`CampaignStatus.cs:14-18`). **Terminal = Completed, Archived.** (No Rejected/Cancelled.)
- Campaign has **no** `DelayedAsOf` predicate and **no** `IsPaused` — so "delayed" is defined inline here (past end date + non-terminal), documented as campaign-local, NOT a shared predicate.
- `Campaign.Create(string name, DateTimeOffset nowUtc, Guid campaignTypeId, CampaignPeriod period, CampaignStatus? initialStatus = null)` — create allows only `Draft` or `Active`; other statuses reached via guarded transitions.
- `CampaignRepository` already holds `_dbContext` (`CampaignRepository.cs:14,19`) — no constructor edit needed. DbSet: `_dbContext.Campaigns`.

**Section semantics (rulings, mirror Projects):** `Total` = all campaigns I manage (any status); `Active` = status ∉ {Completed, Archived}; `Delayed` = `Period.EndDate < now` AND non-terminal; `DueSoon` = non-terminal campaigns with `Period.EndDate` in `[now, dueSoonUntil]`, ascending by `EndDate`, top 5; `DueSoonCount` = full match.

---

## Task 1: Campaign repository read

**Files:**
- Create: `backend/Services/Talim.Erp.Srm/Application/Contracts/Persistence/MineCampaignOverview.cs`
- Modify: `backend/Services/Talim.Erp.Srm/Application/Contracts/Persistence/ICampaignRepository.cs` (append method)
- Modify: `backend/Services/Talim.Erp.Srm/Infrastructure/Repositories/CampaignRepository.cs` (append method)
- Test: `tests/Talim.Erp.Srm.Infrastructure.IntegrationTests/MeCampaignOverviewPersistenceTests.cs`

**Interfaces produced:** `record MineCampaignOverview(int Total, int Active, int Delayed, int DueSoonCount, IReadOnlyList<MineCampaignDueSoonRow> DueSoon)`; `record MineCampaignDueSoonRow(Guid Id, string Name, DateTimeOffset EndDate, string Status)`; `ICampaignRepository.GetMineOverviewAsync(Guid managerUserId, DateTimeOffset nowUtc, DateTimeOffset dueSoonUntil, int dueSoonTake, CancellationToken)`.

- [ ] **Step 1: Struct** — create `MineCampaignOverview.cs`:

```csharp
namespace Talim.Erp.Srm.Application.Contracts.Persistence;

/// <summary>
/// The current user's campaign dashboard, computed database-side in one call: the scalars plus the next campaigns
/// to reach their end date. Scoped to one manager. Mirrors <see cref="MineProjectOverview"/>'s shape. Campaign has
/// no shared "delayed" predicate (unlike Project.DelayedAsOf), so the delayed rule lives in the repository method.
/// </summary>
public sealed record MineCampaignOverview(
    int Total,
    int Active,
    int Delayed,
    int DueSoonCount,
    IReadOnlyList<MineCampaignDueSoonRow> DueSoon);

/// <summary>One campaign nearing its end date. <c>Status</c> is the SmartEnum name, resolved in memory over the
/// truncated list.</summary>
public sealed record MineCampaignDueSoonRow(
    Guid Id,
    string Name,
    DateTimeOffset EndDate,
    string Status);
```

- [ ] **Step 2: Interface method** — append to `ICampaignRepository.cs` (inside the interface):

```csharp
    /// <summary>
    /// The current user's campaign dashboard: how many they manage, how many are active and how many delayed,
    /// and the next few reaching their end date within the window. Scoped to <paramref name="managerUserId"/>.
    /// Active = non-terminal (not Completed/Archived); delayed = past end date and non-terminal — Campaign has no
    /// shared delayed predicate, so that rule lives in the implementation. The due-soon list is materialised and
    /// its status name resolved in memory.
    /// </summary>
    Task<MineCampaignOverview> GetMineOverviewAsync(
        Guid managerUserId,
        DateTimeOffset nowUtc,
        DateTimeOffset dueSoonUntil,
        int dueSoonTake,
        CancellationToken cancellationToken);
```

- [ ] **Step 3: Failing integration test** — create `MeCampaignOverviewPersistenceTests.cs`. Copy the fixture pattern from `tests/Talim.Erp.Srm.Infrastructure.IntegrationTests/CampaignStatisticsPersistenceTests.cs` verbatim (own `PostgreSqlContainer` + `IAsyncLifetime` + `CreateContext()`; seed the catalogue rows a Campaign needs — a `CampaignType`). Use the real `Campaign.Create(name, nowUtc, campaignTypeId, period, initialStatus)` + `SetManager(managerUserId, nowUtc)` + guarded transitions to reach `Completed`/`Archived`. Seed:
  - mine, Active status, ends in 4 days → Total + Active + DueSoon
  - mine, Active status, ended yesterday → Total + Active + Delayed (not DueSoon)
  - mine, Completed (terminal), ends in 3 days → Total only (not Active, not DueSoon)
  - other manager, Active, ends in 2 days → excluded
  Assert `Total=3, Active=2, Delayed=1, DueSoonCount=1`, single DueSoon row with `Name`/`EndDate`/`Status`. Real assertions, nothing commented.

```csharp
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Campaigns.Enums;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

// NOTE: match the exact fixture base/attributes CampaignStatisticsPersistenceTests uses.
public class MeCampaignOverviewPersistenceTests // : <same fixture>
{
    private static readonly DateTimeOffset Now = new(2026, 8, 14, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid Me = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Other = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    // Build a campaign managed by `manager`, ending at `endDate`, in `status` — via the real Create/SetManager/
    // transition APIs. Seed a CampaignType first.

    [Fact]
    public async Task Counts_only_my_campaigns_and_surfaces_the_next_ending()
    {
        // seed the four cases above via the fixture DbContext, then:
        // var sut = new CampaignRepository(dbContext);
        // var result = await sut.GetMineOverviewAsync(Me, Now, Now.AddDays(7), 5, CancellationToken.None);
        // Assert.Equal(3, result.Total);
        // Assert.Equal(2, result.Active);
        // Assert.Equal(1, result.Delayed);
        // Assert.Equal(1, result.DueSoonCount);
        // Assert.Single(result.DueSoon);
    }
}
```

- [ ] **Step 4: Run — expect FAIL** (`GetMineOverviewAsync` missing):
`dotnet test backend/tests/Talim.Erp.Srm.Infrastructure.IntegrationTests --filter FullyQualifiedName~MeCampaignOverviewPersistenceTests -p:NuGetAudit=false`

- [ ] **Step 5: Implement** — append to `CampaignRepository.cs`:

```csharp
    public async Task<MineCampaignOverview> GetMineOverviewAsync(
        Guid managerUserId,
        DateTimeOffset nowUtc,
        DateTimeOffset dueSoonUntil,
        int dueSoonTake,
        CancellationToken cancellationToken)
    {
        var mine = _dbContext.Campaigns.Where(c => c.ManagerUserId == managerUserId);

        var total = await mine.CountAsync(cancellationToken);

        // Active = not in a terminal status. Campaign's terminal set is Completed/Archived (no Rejected/Cancelled).
        var active = await mine.CountAsync(
            c => c.Status != CampaignStatus.Completed && c.Status != CampaignStatus.Archived,
            cancellationToken);

        // Delayed = past its end date and still non-terminal. Campaign has no DelayedAsOf/IsPaused, so this rule
        // is stated here (campaign-local), not reused from the aggregate.
        var delayed = await mine.CountAsync(
            c => c.Period.EndDate < nowUtc
                 && c.Status != CampaignStatus.Completed
                 && c.Status != CampaignStatus.Archived,
            cancellationToken);

        // Due-soon: non-terminal, end date within the window. EndDate is non-nullable (every campaign has one);
        // the `>= nowUtc` bound keeps already-ended campaigns out — those are the delayed ones.
        var dueSoon = mine.Where(c =>
            c.Status != CampaignStatus.Completed
            && c.Status != CampaignStatus.Archived
            && c.Period.EndDate >= nowUtc
            && c.Period.EndDate <= dueSoonUntil);

        var dueSoonCount = await dueSoon.CountAsync(cancellationToken);

        var rows = await dueSoon
            .OrderBy(c => c.Period.EndDate)
            .Take(dueSoonTake)
            .Select(c => new { c.Id, c.Name, EndDate = c.Period.EndDate, c.Status })
            .ToListAsync(cancellationToken);

        var dueSoonRows = rows
            .Select(r => new MineCampaignDueSoonRow(r.Id, r.Name, r.EndDate, r.Status.Name))
            .ToList();

        return new MineCampaignOverview(total, active, delayed, dueSoonCount, dueSoonRows);
    }
```

Add `using Microsoft.EntityFrameworkCore;` and `using Talim.Erp.Srm.Domain.Campaigns.Enums;` if absent.

- [ ] **Step 6: Run — expect PASS.**
- [ ] **Step 7: Hand off** (no git). Files: `MineCampaignOverview.cs`, `ICampaignRepository.cs`, `CampaignRepository.cs`, `MeCampaignOverviewPersistenceTests.cs`.

---

## Task 2: Campaign section query, handler, DTO

**Files:**
- Create: `.../Application/Features/Me/Queries/GetMeCampaignOverview/GetMeCampaignOverviewQuery.cs` + `...Handler.cs`
- Modify: `.../Application/DTOs/MeOverviewDto.cs` (APPEND campaign section DTOs; do NOT remove existing task/project/composite records)
- Test: `tests/Talim.Erp.Srm.Application.UnitTests/MeCampaignOverviewHandlerTests.cs`

**Interfaces produced:** `record GetMeCampaignOverviewQuery(Guid UserId, DateTimeOffset NowUtc, DateTimeOffset DueSoonUntil, int DueSoonTake) : IRequest<Result<MeCampaignOverviewDto>>`; `record MeCampaignOverviewDto(int Total, int Active, int Delayed, int DueSoonCount, IReadOnlyList<MeCampaignDueSoonDto> DueSoon)`; `record MeCampaignDueSoonDto(Guid Id, string Name, DateTimeOffset EndDate, string Status)`.

- [ ] **Step 1: Append DTOs** to `MeOverviewDto.cs`:

```csharp
/// <summary>The current user's campaign dashboard. <c>DueSoonCount</c> is the full count; <c>DueSoon</c> the
/// truncated list.</summary>
public sealed record MeCampaignOverviewDto(
    int Total,
    int Active,
    int Delayed,
    int DueSoonCount,
    IReadOnlyList<MeCampaignDueSoonDto> DueSoon);

public sealed record MeCampaignDueSoonDto(
    Guid Id,
    string Name,
    DateTimeOffset EndDate,
    string Status);
```

- [ ] **Step 2: Query** — `GetMeCampaignOverviewQuery.cs`:

```csharp
using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Me.Queries.GetMeCampaignOverview;

/// <summary>The current user's campaign section. An internal composable, like the task and project sections:
/// identity and instant come from <c>GetMeOverviewQuery</c>.</summary>
public sealed record GetMeCampaignOverviewQuery(
    Guid UserId,
    DateTimeOffset NowUtc,
    DateTimeOffset DueSoonUntil,
    int DueSoonTake) : IRequest<Result<MeCampaignOverviewDto>>;
```

- [ ] **Step 3: Failing unit test** — `MeCampaignOverviewHandlerTests.cs`:

```csharp
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Me.Queries.GetMeCampaignOverview;

namespace Talim.Erp.Srm.Application.UnitTests;

public class MeCampaignOverviewHandlerTests
{
    private static readonly Guid Me = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly DateTimeOffset Now = new(2026, 8, 14, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Maps_repository_result_to_the_dto()
    {
        var repo = new Mock<ICampaignRepository>();
        var endDate = Now.AddDays(5);
        repo
            .Setup(r => r.GetMineOverviewAsync(Me, Now, Now.AddDays(7), 5, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MineCampaignOverview(
                Total: 6, Active: 4, Delayed: 2, DueSoonCount: 1,
                DueSoon: [new MineCampaignDueSoonRow(
                    Guid.Parse("22222222-2222-2222-2222-222222222222"), "Ramadan drive", endDate, "Active")]));

        var handler = new GetMeCampaignOverviewQueryHandler(repo.Object);

        var result = await handler.Handle(
            new GetMeCampaignOverviewQuery(Me, Now, Now.AddDays(7), 5), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(6, result.Value.Total);
        Assert.Equal(4, result.Value.Active);
        Assert.Equal(2, result.Value.Delayed);
        Assert.Equal(1, result.Value.DueSoonCount);
        var row = Assert.Single(result.Value.DueSoon);
        Assert.Equal("Ramadan drive", row.Name);
        Assert.Equal(endDate, row.EndDate);
        Assert.Equal("Active", row.Status);
    }
}
```

- [ ] **Step 4: Run — expect FAIL.**
`dotnet test backend/tests/Talim.Erp.Srm.Application.UnitTests --filter FullyQualifiedName~MeCampaignOverviewHandlerTests` (add `-p:NuGetAudit=false` only if NU1903).

- [ ] **Step 5: Implement** — `GetMeCampaignOverviewQueryHandler.cs`:

```csharp
using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Me.Queries.GetMeCampaignOverview;

public sealed class GetMeCampaignOverviewQueryHandler(ICampaignRepository repository)
    : IRequestHandler<GetMeCampaignOverviewQuery, Result<MeCampaignOverviewDto>>
{
    private readonly ICampaignRepository _repository = repository;

    public async ValueTask<Result<MeCampaignOverviewDto>> Handle(
        GetMeCampaignOverviewQuery request, CancellationToken cancellationToken)
    {
        var mine = await _repository.GetMineOverviewAsync(
            request.UserId, request.NowUtc, request.DueSoonUntil, request.DueSoonTake, cancellationToken);

        return Result<MeCampaignOverviewDto>.Success(new MeCampaignOverviewDto(
            mine.Total,
            mine.Active,
            mine.Delayed,
            mine.DueSoonCount,
            [.. mine.DueSoon.Select(r => new MeCampaignDueSoonDto(r.Id, r.Name, r.EndDate, r.Status))]));
    }
}
```

- [ ] **Step 6: Run — expect PASS.**
- [ ] **Step 7: Hand off** (no git).

---

## Task 3: Wire Campaigns into the composite, endpoint, response, mapper, doc

**Files:**
- Modify: `.../Application/DTOs/MeOverviewDto.cs` (add `Campaigns` to composite `MeOverviewDto`)
- Modify: `.../Application/Features/Me/Queries/GetMeOverview/GetMeOverviewQueryHandler.cs` (dispatch campaign sub-query; include in Empty)
- Modify: `.../Shared/Talim.Erp.ApiContracts/Srm/Responses/MeOverviewResponse.cs` (add campaign responses + `Campaigns` member)
- Modify: `.../Application/Features/Me/Mappers/MeOverviewMappers.cs` (map campaigns)
- Modify: `tests/.../UnitTests/MeOverviewHandlerTests.cs` (assert campaigns + sub-query dispatch)
- Modify: `tests/.../UnitTests/MeOverviewEndpointTests.cs` (assert campaigns section)
- Modify: `backend/docs/API.md` ("Get My Overview" — add campaigns)

**Interfaces consumed:** `GetMeCampaignOverviewQuery → MeCampaignOverviewDto` (Task 2).

- [ ] **Step 1: Composite DTO** — change the composite record in `MeOverviewDto.cs` to add `Campaigns` (keep `GeneratedAt, Tasks, Projects` order, append `Campaigns` last):

```csharp
public sealed record MeOverviewDto(
    DateTimeOffset GeneratedAt,
    MeTaskOverviewDto Tasks,
    MeProjectOverviewDto Projects,
    MeCampaignOverviewDto Campaigns);
```

- [ ] **Step 2: Composite handler** — in `GetMeOverviewQueryHandler.cs`, add the campaign sub-query dispatch and include it in both the success and Empty paths. Add `using Talim.Erp.Srm.Application.Features.Me.Queries.GetMeCampaignOverview;`. The handler becomes:

```csharp
        var dueSoonUntil = generatedAt.AddDays(MeOverviewDefaults.DueSoonWindowDays);

        var tasks = await _mediator.Send(
            new GetMeTaskOverviewQuery(userId, generatedAt, dueSoonUntil, MeOverviewDefaults.DueSoonTake),
            cancellationToken);
        var projects = await _mediator.Send(
            new GetMeProjectOverviewQuery(userId, generatedAt, dueSoonUntil, MeOverviewDefaults.DueSoonTake),
            cancellationToken);
        var campaigns = await _mediator.Send(
            new GetMeCampaignOverviewQuery(userId, generatedAt, dueSoonUntil, MeOverviewDefaults.DueSoonTake),
            cancellationToken);

        return Result<MeOverviewDto>.Success(
            new MeOverviewDto(generatedAt, tasks.Value, projects.Value, campaigns.Value));
```

And update `Empty` to:

```csharp
    private static MeOverviewDto Empty(DateTimeOffset generatedAt) =>
        new(generatedAt,
            new MeTaskOverviewDto(0, 0, 0, 0, []),
            new MeProjectOverviewDto(0, 0, 0, 0, []),
            new MeCampaignOverviewDto(0, 0, 0, 0, []));
```

- [ ] **Step 3: Wire response** — in `MeOverviewResponse.cs`, add `Campaigns` to the composite and add the two campaign response records:

```csharp
public sealed record MeOverviewResponse(
    DateTimeOffset GeneratedAt,
    MeTaskOverviewResponse Tasks,
    MeProjectOverviewResponse Projects,
    MeCampaignOverviewResponse Campaigns);
```
```csharp
public sealed record MeCampaignOverviewResponse(
    int Total,
    int Active,
    int Delayed,
    int DueSoonCount,
    IReadOnlyList<MeCampaignDueSoonResponse> DueSoon);

public sealed record MeCampaignDueSoonResponse(
    Guid Id,
    string Name,
    DateTimeOffset EndDate,
    string Status);
```

- [ ] **Step 4: Mapper** — in `MeOverviewMappers.cs`, add the campaign member to the composite mapping and a private `ToResponse(MeCampaignOverviewDto)`:

```csharp
    public static MeOverviewResponse ToResponse(MeOverviewDto dto) =>
        new(dto.GeneratedAt, ToResponse(dto.Tasks), ToResponse(dto.Projects), ToResponse(dto.Campaigns));

    private static MeCampaignOverviewResponse ToResponse(MeCampaignOverviewDto dto) =>
        new(dto.Total, dto.Active, dto.Delayed, dto.DueSoonCount,
            [.. dto.DueSoon.Select(r => new MeCampaignDueSoonResponse(r.Id, r.Name, r.EndDate, r.Status))]);
```

- [ ] **Step 5: Update composite handler test** — in `MeOverviewHandlerTests.cs`:
  - Add a `MeCampaignOverviewDto Campaigns = new(6, 4, 2, 1, []);` fixture.
  - In `SubQueries()`, add a setup for `GetMeCampaignOverviewQuery → Result<MeCampaignOverviewDto>.Success(Campaigns)`.
  - In `Composes_both_sections_against_one_instant`: assert `result.Value.Campaigns.Total == 6` and add a `mediator.Verify` for `GetMeCampaignOverviewQuery` with the same `UserId/NowUtc/DueSoonUntil==now+7d/DueSoonTake==5`.
  - In `Unprovisioned_user_gets_an_empty_dashboard`: assert `result.Value.Campaigns.Total == 0` and `Empty(result.Value.Campaigns.DueSoon)`. (The existing `Times.Never` on the task-query interface still holds; optionally add one for `GetMeCampaignOverviewQuery`.)
  Add `using Talim.Erp.Srm.Application.Features.Me.Queries.GetMeCampaignOverview;`.

- [ ] **Step 6: Update endpoint test** — in `MeOverviewEndpointTests.cs`, extend the `Overview` fixture with a `Campaigns` section (e.g. `new MeCampaignOverviewDto(6, 4, 2, 1, [ new MeCampaignDueSoonDto(<guid>, "Ramadan drive", GeneratedAt.AddDays(6), "Active") ])`) and assert `ok.Value.Campaigns.Total == 6` and the single campaign DueSoon row's `Name`.

- [ ] **Step 7: Update `docs/API.md`** — in the "Get My Overview" section, change the response shape to `{ generatedAt, tasks, projects, campaigns }` and add a `campaigns` bullet block mirroring `projects`:

```
`campaigns` (scoped to campaigns the caller manages, by `managerUserId`) carries
`{ total, active, delayed, dueSoonCount, dueSoon[] }`:
- `total` — all campaigns the caller manages, any status.
- `active` — campaigns not in a terminal status (`Completed` / `Archived`).
- `delayed` — campaigns past their end date at `generatedAt` (still non-terminal).
- `dueSoonCount` — non-terminal campaigns whose end date falls within the window; `dueSoon` is the soonest **5**, ascending by `endDate`, each `{ id, name, endDate, status }`.
```

- [ ] **Step 8: Run everything — expect PASS.**
  - `dotnet test backend/tests/Talim.Erp.Srm.Application.UnitTests`
  - `dotnet test backend/tests/Talim.Erp.Srm.Infrastructure.IntegrationTests -p:NuGetAudit=false`

- [ ] **Step 9: Hand off** (no git).

---

## Self-Review (plan author)

- Campaign section mirrors Projects; the one real divergence — no `DelayedAsOf`/`IsPaused` and non-nullable `EndDate` — is handled inline with documented rulings. ✓
- Field trace: `MineCampaignOverview` → `MeCampaignOverviewDto` → `MeCampaignOverviewResponse`, `Name`/`EndDate`/`Status` consistent (Campaign uses `Name`, not `Title`). ✓
- Composite/endpoint/mapper/tests/doc all updated so the new `Campaigns` member cannot be half-wired. ✓
- Reuses `MeOverviewDefaults` (7/5); one clock read unchanged. ✓
- No package additions; local FakeTimeProvider convention; no git. ✓
