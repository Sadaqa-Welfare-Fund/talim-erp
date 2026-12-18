## Context

The SRM `Partner` aggregate already supports Create, Get, List and guarded status transitions. The
frontend edit form exists but its Save is disabled pending a backend update endpoint. `Partner` has no
mutation method for its editable profile — only `Create(name, nowUtc, profile)`, `Rename`, individual
governance methods (`SignMou`, `ApproveForNewProjects`, `SetDueDiligenceStatus`, `SetPrimaryContact`)
and the status transitions. The `CreatePartner` feature (command/handler/validator + `PartnerProfile`
DTO + `PartnerMappers`) is the direct template for the write path.

The domain groups by aggregate (`Domain/Partners/` — `Partner`, `PartnerProfile`, plus `Enums`,
`Events`, `Specifications`, `ValueObjects` subfolders), namespaces follow folders. The write path is
now thin: the feature mapper owns command→construction-input resolution — `CreatePartnerCommandHandler`
is `PartnerMappers.ToProfile(request)` + `Partner.Create(...)`, with SmartEnum/value-object resolution
living in `PartnerMappers.ToProfile`, not the handler.

Constraints:
- Endpoint idiom is FastEndpoints with a typed `Results<Ok<...>, ValidationProblem, ProblemHttpResult>`
  union; validation is stateless in a FluentValidation validator, value-object throws are mapped to
  `Result.Invalid` by `DomainExceptionBehavior`. The sadaqa `UpdateSupplier` mirrors the *domain* shape
  only — its manual `Send.ErrorsAsync` style is not copied.
- Convention: lifecycle/governance state is never mutated through create/update; it has dedicated
  guarded channels.
- Convention: the feature mapper is the single home for command→profile resolution; the handler stays thin.

## Goals / Non-Goals

**Goals:**
- Persist a full-replace update of the partner's editable profile via `PUT /api/partners/{id}`.
- Reuse the `CreatePartner` shapes (`PartnerProfile`, mappers, validation rules) so update and create
  stay symmetric.
- Unblock the existing edit form (backend contract only).

**Non-Goals:**
- Mutating `status`, `dueDiligenceStatus`, `mouSigned`, `approvedForNewProjects` or `primaryContactId`
  (governance is a separate follow-up change `add-partner-governance`).
- Optimistic concurrency / conflict detection.
- Frontend Save wiring.
- Partner name uniqueness (create does not enforce it; update stays consistent and does not either).

## Decisions

### 1. Aggregate mutation: a single `Update(PartnerProfile)` method

Add `Partner.Update(PartnerProfile profile)` that full-replaces the profile cluster, mirroring how
`Create` consumes the same `PartnerProfile`. Name is applied via the existing `Rename`.

- **Alternative — granular setters** (sadaqa `Supplier.UpdateContact/UpdateRating` style): rejected —
  the partner profile has ~17 fields; a setter per field is noise where `Create` already proves the
  full-profile shape works.
- **Alternative — reconstruct the aggregate** via `Create`: rejected — loses `Id`, audit columns and
  status.

`Update` reuses the private `Replace<T>` helper already used by `Create` for the seven jsonb lists.

### 2. Full-replace (PUT), not partial-merge (PATCH)

Editable fields absent from the request are cleared. The edit form fetches the partner and round-trips
its complete state, so clearing only fires on an explicit clear.

- **Alternative — PATCH tri-state**: rejected for now — distinguishing "absent" from "null" in
  System.Text.Json is costly and there is no consumer needing partial updates.

### 3. Bank accounts are rebuilt through the invariant, not bulk-assigned

`Update` clears `_bankAccounts` and re-adds each supplied account via `AddBankAccount`, so the "one
official account" invariant (`DemoteOfficialAccounts`) re-runs. Bank accounts are jsonb with no
identity, so a rebuild is safe.

### 4. Thin handler that delegates resolution to the mapper

`UpdatePartnerCommandHandler` loads via `IPartnerRepository.GetByIdAsync` → `NotFound` when absent →
`var profile = PartnerMappers.ToProfile(command)` → `partner.Rename(command.Name)` →
`partner.Update(profile)` → `repository.UpdateAsync` → `PartnerMappers.ToDto`. Resolution
(SmartEnum/value-object) is NOT done in the handler — it lives in `ToProfile`, matching the current
`CreatePartnerCommandHandler`. Residual value-object throws are mapped by `DomainExceptionBehavior`.

### 5. One `ToProfile` for both commands via a shared input contract

`PartnerMappers.ToProfile` currently takes `CreatePartnerCommand`. Rather than duplicate the resolution,
extract an interface `IPartnerProfileCommand` carrying the profile fields (everything except `Name`,
which the aggregate takes directly, and `Id`); both `CreatePartnerCommand` and `UpdatePartnerCommand`
implement it, and `ToProfile(IPartnerProfileCommand)` serves both.

- **Alternative — a `ToProfile(UpdatePartnerCommand)` overload**: rejected — duplicates the resolution
  the mapper is meant to own as a single source.
- **Drift risk**: the governance change (`add-partner-governance`) adds dedicated endpoints, not profile
  fields, so the two commands do not diverge on the profile shape — the shared contract stays valid.

### 6. Validator: dedicated `UpdatePartnerCommandValidator`

Rules are the create rules plus `Id NotEmpty`. Kept as its own class for now (duplication over a shared
base), matching the module's current per-feature validator style; extracting shared rules can be a later
refactor if a third command appears.

### 7. Route + contract

`PartnerApiRoutes.Update = $"{Base}/{{id}}"` (PUT on the base/{id}). `UpdatePartnerRequest` mirrors
`CreatePartnerRequest`; `id` comes from the route (`Route<Guid>("id")`), not the body. Response is
`200 Ok<PartnerResponse>` (mirrors `ChangePartnerStatusEndpoint`).

## Risks / Trade-offs

- **No optimistic concurrency → lost update** on concurrent edits (last-write-wins). → Accepted as
  existing codebase-wide debt; documented, not fixed here. Revisit if multi-editor conflicts surface.
- **Full-replace clobber** if a client sends a partial body. → Contract requires the complete editable
  state; the edit form already round-trips it. Documented in the spec's full-replace scenario.
- **Create/Update validator duplication.** → Accepted; a shared base is deferred until a third consumer
  justifies it.
- **`Update` drifting from `Create`** as the profile grows. → Both consume the same `PartnerProfile` and
  `Replace` helper, so the resolution/apply logic stays in one shape.

## Open Questions

- None blocking. Frontend Save wiring and governance (`add-partner-governance`) are tracked as separate
  changes.
