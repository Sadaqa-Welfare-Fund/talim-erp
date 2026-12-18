## Context

`Partner` currently makes `PartnerType`, `Email`, `Phone` and `Address` nullable and optional; `Create`
guards only `name` and the profile object. The developer has already flipped those four properties to
non-nullable on the aggregate, which makes the Srm project **fail to compile** (CS8618 uninitialized in
both constructors; CS8601 nullable→non-nullable in `Create`/`Update`) because `PartnerProfile` and the
mapper still treat them as optional. Status is born fixed `Draft`. Two free-text columns
(`RecommendationSummary`, `ApprovalReason`) map to `text`, tripping the EF "unlimited string length"
analyzer. The dev SRM database is disposable (single developer, no shared data).

## Goals / Non-Goals

**Goals:**
- Make `partnerType`, `email`, `phone`, `address` required — compiler-enforced and validated.
- Let the create request choose the birth status among `{Draft, Active}`, default `Draft`.
- Bound the two free-text fields' length.
- Reset SRM migrations to a single clean `InitialCreate` reflecting the new model.

**Non-Goals:**
- Changing the guarded transition state machine or the update contract (update still never touches status).
- Governance behaviour (from `add-partner-governance`) — only its columns are folded into the fresh migration.
- Any non-dev database concerns (no production/staging data exists).

## Decisions

### 1. Required core enforced in the aggregate via `Guard.Against.Null`

`PartnerProfile`'s four core fields become non-nullable. `Create` guards each with
`Guard.Against.Null(profile.Email)` etc., which both enforces the invariant and satisfies nullable-reference
flow analysis. The EF parameterless constructor uses `= null!;` initializers on the four properties (the
standard "EF will set it" pattern) to silence CS8618. `Update` applies the same required set.

### 2. Optional create-time status, default `Draft`, constrained to `{Draft, Active}`

`Create(name, nowUtc, profile, PartnerStatus? initialStatus = null)` resolves to `Draft` when null and
**guards** `initialStatus ∈ {Draft, Active}` (a `BusinessRuleViolationException` otherwise) — defence in
depth alongside the validator's catalogue rule. This keeps the guarded transition machine intact: birth is
a constrained entry point, every later change still goes through `Activate/Suspend/Archive/Restore`. Update
still never sets status. This refines the lifecycle convention from *born-fixed-Draft* to
*born-chosen-{Draft|Active}*.

- **Alternative — required status (no default)**: rejected — forces every create to specify status; the
  90% "draft" case benefits from an omittable default.
- **Alternative — born Active + drop `Draft`**: rejected — removes a still-useful state and shrinks the
  machine; the chosen approach keeps `Draft` as an explicit option.

### 3. Bounded free-text

EF maps `RecommendationSummary` `HasMaxLength(2000)` and `ApprovalReason` `HasMaxLength(1000)` (dropping
`text`); the validators gain matching `MaximumLength` rules (`ApprovalReason` already had 1000). Clears the
analyzer warning and gives the columns a defined bound.

### 4. Migration reset (dev-only)

Delete `InitialCreate`, `AddPartnerGovernance` and `SrmDbContextModelSnapshot`, regenerate one
`InitialCreate` from the new model, and drop/recreate the dev SRM database. Justified because the DB is
disposable and single-developer; the migration history would otherwise mismatch the renamed/rebuilt model.
Only `SrmDbContext` is touched — Identity/Notifications migrations are separate and untouched.

- **Risk**: if any other environment had applied the old migrations, regenerating `InitialCreate` breaks
  its history. → Accepted: no such environment exists (stated by the developer).

## Risks / Trade-offs

- **Required email/phone/address vs. "draft" semantics** → a `Draft` partner must still carry full core
  data; `Draft` now means "created, not yet activated", not "incomplete". Accepted per product decision.
- **Supersedes an archived scenario** → `add-partner-update`'s "omitted editable field is cleared" no
  longer holds for `email`/`address` (required, cannot be cleared). The update validator now requires them
  too; documented here rather than reopening the archived change.
- **Large test churn** → nearly every partner test built an empty/minimal profile. Mitigate with a single
  shared `ValidProfile()` test helper so the change is mechanical.
- **Birth-as-Active bypasses `Activate()`** → today `Activate` only sets status (no side-effect), so
  nothing is lost; if it later gains events, revisit whether birth-Active should route through it.

## Migration Plan

1. Land the code (entity guards, profile, mapper, validators, EF config, command/request).
2. `dotnet ef migrations remove` twice (or delete the three files), then
   `dotnet ef migrations add InitialCreate`.
3. `dotnet ef database drop` + `dotnet ef database update` (or let the host migrate on boot).
4. Rollback: revert the code and regenerate — no data to preserve.

## Open Questions

- None blocking. Frontend consumption of the new required fields / `status` choice is out of scope (backend only).
