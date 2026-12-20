## Context

Four Partner PR review points, bundled into one change per the author's request. They span two natures: a broad-blast-radius structural reorg of the Domain layer, and three small targeted read/write fixes. The Domain currently buckets by technical kind (`Domain/Aggregates`, `Domain/Enums`, `Domain/ValueObjects`, `Domain/Events`, `Domain/Specifications`), which misfiles `PartnerProfile` (a construction input, not an aggregate) and does not scale as the Contact aggregate arrives. The `srm-module-naming` fitness function requires namespaces to start with `Talim.Erp.Srm` — `Domain.Partners` still satisfies it. Arch rules use `ResideInNamespaceStartingWith("...Domain")`, which `Domain.Partners` also satisfies.

## Goals / Non-Goals

**Goals:**
- One-folder-per-aggregate Domain layout for Partner, documented as the convention for future aggregates.
- Reusable command→`PartnerProfile` mapping in `PartnerMappers` (ready for the upcoming Update flow).
- `AsNoTracking` on the partners list read path.
- Out-of-range page requests rejected with `400`, not `500`.

**Non-Goals:**
- Creating or migrating a Contact aggregate (does not exist yet; convention only guides it).
- Any API contract, schema, or DB change.
- Splitting into multiple OpenSpec changes (author chose a single spec; task ordering isolates the reorg commit instead).

## Decisions

**1. Folder-per-aggregate with folder-following namespaces.** `Domain/Partners/{Partner,PartnerProfile}` at the slice root plus `Enums/`, `Events/`, `Specifications/`, `ValueObjects/` subfolders (`BankAccount` under `ValueObjects/`); namespaces become `Talim.Erp.Srm.Domain.Partners[.Enums|.Events|.Specifications|.ValueObjects]`.
- *Alternative — keep old namespace with new folders:* rejected (violates C# convention, confuses tooling).
- SRM SmartEnums are Partner-domain concepts (also served as catalogues by `GetCataloguesEndpoint`); they move under `Domain/Partners/Enums`. `Country`/`Language` stay in SharedKernel — untouched.

**2. Write-side mapper `ToProfile`.** Add `PartnerMappers.ToProfile(command) → PartnerProfile`, moving the `Resolve`/`ResolveList` SmartEnum resolution and value-object construction out of the handler. This extends `object-mapping` (mapper now does read + command→construction-input) without touching the "request→command inline in endpoint" rule — those are different mappings. Throwing behavior is intentional: VO/SmartEnum factory throws propagate to `DomainExceptionBehavior` → `Result.Invalid`.

**3. `AsNoTracking` via Ardalis, not EF.** `Query...AsNoTracking()` in `PartnersListSpecification` is an `Ardalis.Specification` builder extension (already a Domain dependency), so it does not breach `Domain_layer_has_no_infrastructure_dependencies` — same reasoning as the existing choice to avoid `EF.Functions.ILike`. Per-spec opt-in, not a global `QueryTrackingBehavior`, so write paths keep tracking for load-modify-save.

**4. Offset overflow guard in the validator.** Cross-field rule `(long)(PageNumber - 1) * PageSize <= int.MaxValue` in `ListPartnersQueryValidator`. Precise (rejects only genuinely overflowing combinations, no arbitrary product cap) and turns a query-time `500` into a `400` at the pipeline boundary. Spec arithmetic stays `int` — safe once the validator guards it.
- *Alternative — fixed `PageNumber` max:* simpler message but arbitrary number; rejected in favor of the self-justifying `long` guard.

**5. EF snapshot regenerated, no migration.** Snapshot and migration Designer files reference types by string (`modelBuilder.Entity("Talim.Erp.Srm.Domain.Aggregates.Partner", …)`), so moving types does not break compilation. Regenerate `SrmDbContextModelSnapshot.cs` so the design-time baseline matches the new namespaces (otherwise the next `migrations add` sees a phantom entity rename). Historical `InitialCreate.Designer.cs` left untouched (it is history, and strings do not break the build). No schema change ⇒ no new migration.

## Risks / Trade-offs

- **Large reorg blast radius (~16 src + 3 test + arch anchor + snapshot)** → keep the reorg as its own commit (task group 1) so it is reviewable/revertable independently of the behavioral fixes, honoring the small-sequential-changes preference within a single spec.
- **Arch test compile break:** `ArchitectureRulesTests.cs` anchors the Partner assembly via `typeof(Srm.Domain.Aggregates.Partner)` → must update to `Domain.Partners.Partner` in the same commit or the test project won't build.
- **Stale snapshot risk:** if the snapshot is not regenerated, the next migration diff is noisy/destructive → verify `dotnet ef migrations add` produces an empty diff after the reorg (do not commit that probe migration).
- **Bundling four concerns in one change** → mitigated by ordered, single-concern commits and clear task groups; the reorg lands first because the fixes reference the new namespaces.

## Migration Plan

1. Reorg + namespaces + arch anchor + snapshot regen (verify empty `ef migrations add` diff), one commit.
2. AGENTS.md convention doc.
3. `ToProfile` mapper extraction + thin handler.
4. `AsNoTracking`.
5. Offset guard + validator test.

Rollback: each commit is independent; reverting the reorg commit restores the old namespaces without affecting DB state (no schema change was made).
