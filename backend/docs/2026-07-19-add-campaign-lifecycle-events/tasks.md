## 1. Domain events

- [x] 1.1 Add `Domain/Campaigns/Events/CampaignPlannedDomainEvent.cs` — `: DomainEventBase`, `(Guid campaignId, DateTimeOffset occurredOnUtc)`, exposing `CampaignId` (mirror `CampaignCreatedDomainEvent`).
- [x] 1.2 Add `CampaignActivatedDomainEvent.cs` (same shape).
- [x] 1.3 Add `CampaignCompletedDomainEvent.cs` (same shape).
- [x] 1.4 Add `CampaignReopenedDomainEvent.cs` (same shape).
- [x] 1.5 Add `CampaignArchivedDomainEvent.cs` (same shape).
- [x] 1.6 Add `CampaignRestoredDomainEvent.cs` (same shape).

## 2. Aggregate transitions

- [x] 2.1 `Campaign.Plan()` → `Plan(DateTimeOffset nowUtc)`: after the guard sets `Status = Planned`, `RegisterDomainEvent(new CampaignPlannedDomainEvent(Id, nowUtc))`.
- [x] 2.2 `Campaign.Activate()` → `Activate(DateTimeOffset nowUtc)`: register `CampaignActivatedDomainEvent`.
- [x] 2.3 `Campaign.Complete()` → `Complete(DateTimeOffset nowUtc)`: register `CampaignCompletedDomainEvent`.
- [x] 2.4 `Campaign.Reopen()` → `Reopen(DateTimeOffset nowUtc)`: register `CampaignReopenedDomainEvent`.
- [x] 2.5 `Campaign.Archive()` → `Archive(DateTimeOffset nowUtc)`: register `CampaignArchivedDomainEvent`.
- [x] 2.6 `Campaign.Restore()` → `Restore(DateTimeOffset nowUtc)`: register `CampaignRestoredDomainEvent`.
- [x] 2.7 Update the XML-doc block on the transitions to note each raises its event and takes `nowUtc`.

## 3. Handlers

- [x] 3.1 Add `Application/Features/Campaigns/Events/CampaignLifecycleDomainEventHandlers.cs` with six logging `INotificationHandler<T>` classes (one per event), mirroring `CampaignCreatedDomainEventHandler`.

## 4. Command handler

- [x] 4.1 `ChangeCampaignStatusCommandHandler`: inject `TimeProvider`; pass `timeProvider.GetUtcNow()` into whichever transition it routes to (`Plan`/`Activate`/`Complete`/`Reopen`/`Archive`/`Restore`).

## 5. Tests

- [x] 5.1 Campaign domain unit tests: each transition registers its event carrying the campaign id and the supplied `nowUtc`; assert an illegal (rejected) transition registers no lifecycle event.
- [x] 5.2 Update existing campaign tests / test data that call the transitions without a timestamp (compiler will flag every call site — `CampaignTests`, `CampaignStatusRoutingTests`, `CampaignPersistenceTests`).
- [~] 5.3 Handler-dispatch integration test — not added. Dispatch is unchanged (TransactionBehavior drains domain events pre-commit, already covered for the created event); the build proves every lifecycle event has a handler (MSG0005). A dedicated dispatch test needs Docker (Testcontainers), unavailable here.

## 6. Verify

- [x] 6.1 `dotnet build Talim.Erp.slnx` — 0 warnings, 0 errors (build also proves every event has a handler, MSG0005).
- [x] 6.2 `dotnet test` — SRM Domain 190 (+7 lifecycle-event tests), SRM Application 158, Architecture fitness 15 — all green. Integration (Testcontainers) not run — Docker unavailable; no schema/persistence change in this change, so integration risk is low.
