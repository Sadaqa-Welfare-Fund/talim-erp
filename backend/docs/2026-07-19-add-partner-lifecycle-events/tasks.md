## 1. Domain events

- [x] 1.1 Add `Domain/Partners/Events/PartnerActivatedDomainEvent.cs` — `: DomainEventBase`, `(Guid partnerId, DateTimeOffset occurredOnUtc)`, exposing `PartnerId` (mirror `PartnerMouSignedDomainEvent`).
- [x] 1.2 Add `PartnerSuspendedDomainEvent.cs` (same shape).
- [x] 1.3 Add `PartnerArchivedDomainEvent.cs` (same shape).
- [x] 1.4 Add `PartnerRestoredDomainEvent.cs` (same shape).

## 2. Aggregate transitions

- [x] 2.1 `Partner.Activate()` → `Activate(DateTimeOffset nowUtc)`: after the guard sets `Status = Active`, `RegisterDomainEvent(new PartnerActivatedDomainEvent(Id, nowUtc))`.
- [x] 2.2 `Partner.Suspend()` → `Suspend(DateTimeOffset nowUtc)`: register `PartnerSuspendedDomainEvent` after the state change.
- [x] 2.3 `Partner.Archive()` → `Archive(DateTimeOffset nowUtc)`: register `PartnerArchivedDomainEvent` after the state change.
- [x] 2.4 `Partner.Restore()` → `Restore(DateTimeOffset nowUtc)`: register `PartnerRestoredDomainEvent` after the state change.
- [x] 2.5 Update the XML-doc block on the transitions to note each raises its event and takes `nowUtc`.

## 3. Handlers

- [x] 3.1 Add `Application/Features/Partners/Events/PartnerLifecycleDomainEventHandlers.cs` with four logging `INotificationHandler<T>` classes (one per event), mirroring `PartnerGovernanceDomainEventHandlers`.

## 4. Command handler

- [x] 4.1 `ChangePartnerStatusCommandHandler`: inject `TimeProvider`; pass `timeProvider.GetUtcNow()` into whichever transition it routes to (`Activate`/`Restore`/`Suspend`/`Archive`).

## 5. Tests

- [x] 5.1 Partner domain unit tests: each transition registers its event carrying the partner id and the supplied `nowUtc`; assert an illegal (rejected) transition registers no lifecycle event.
- [x] 5.2 Update any existing partner tests / test data that call `Activate`/`Suspend`/`Archive`/`Restore` without a timestamp (compiler will flag every call site).
- [~] 5.3 Handler-dispatch integration test — not added. Dispatch is unchanged (TransactionBehavior drains domain events pre-commit, already covered for the compliance events); the build proves every lifecycle event has a handler (MSG0005). A dedicated dispatch test needs Docker (Testcontainers), unavailable here.

## 6. Verify

- [x] 6.1 `dotnet build Talim.Erp.slnx` — 0 warnings, 0 errors (build also proves every event has a handler, MSG0005).
- [x] 6.2 `dotnet test` — SRM Domain 177 (incl. 5 new lifecycle-event tests), SRM Application 149, Architecture fitness 15 — all green. Integration (Testcontainers) not run — Docker unavailable; no schema/persistence change in this change, so integration risk is low.
