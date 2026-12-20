## 1. The change-detection seam

- [x] 1.1 Add `IAggregateChangeProbe` to `Application/Common/`: one method taking a tracked aggregate and returning the names of its modified root-entry properties; document that it returns names and never values, that it costs no query, and that owned value objects and collections are invisible to it
- [x] 1.2 Implement `AggregateChangeProbe` in `Infrastructure/Persistence/` over `SrmDbContext.ChangeTracker`, using the entity entry's modified properties
- [x] 1.3 Register the probe in `SrmModuleExtensions.AddSrmModuleServices`
- [x] 1.4 Document in the seam itself that it must be called **after** the setters and **before** `UpdateAsync`, so a future caller does not reorder it into working-by-accident

## 2. Domain — Partner (two acts, two events)

- [x] 2.1 Add `PartnerProfileUpdatedDomainEvent` carrying the partner id, the changed field names and `OccurredOnUtc`
- [x] 2.2 Add `PartnerComplianceUpdatedDomainEvent` with the same shape
- [x] 2.3 Add `Partner.RecordProfileUpdated(nowUtc, detectedFields)` — no exclusions; apply the two-empty-lists rule and raise
- [x] 2.4 Add `Partner.RecordComplianceUpdated(nowUtc, detectedFields)` — excluding `DueDiligenceStatus`, which already raises `PartnerDueDiligenceChangedDomainEvent`; write the exclusion list as a named constant on the aggregate with the reason beside it

## 3. Domain — Contact, Campaign, Project, Task

- [x] 3.1 `ContactUpdatedDomainEvent` + `Contact.RecordUpdated(nowUtc, detectedFields)` excluding `PartnerId`
- [x] 3.2 Confirm against `Contact.LinkToPartner` whether unlinking also clears the primary-for-partner marker; if it does, add `IsPrimaryForPartner` to the contact's exclusion list
- [x] 3.3 `CampaignUpdatedDomainEvent` + `Campaign.RecordUpdated(nowUtc, detectedFields)` excluding `ManagerUserId`
- [x] 3.4 `ProjectUpdatedDomainEvent` + `Project.RecordUpdated(nowUtc, detectedFields)` excluding `ManagerUserId`
- [x] 3.5 `TaskItemUpdatedDomainEvent` + `TaskItem.RecordUpdated(nowUtc, detectedFields)` excluding `AssigneeUserId`; keep it a separate method from `Update`, since the detected list does not exist until after the mutation

## 4. Shared description composition

- [x] 4.1 Add the field-name derivation: split the PascalCase identifier into words, drop a trailing `Id`/`UserId`. Place it where the log handlers can share it without a slice reaching into another slice's folder
- [x] 4.2 Cap the description at five named fields, summarising the remainder as a count, so it cannot approach the log's bounded description length
- [x] 4.3 Compose the generic form used when nothing was detected

## 5. Application — the log handlers

- [x] 5.1 `Partners/Events/PartnerUpdateActivityLogHandlers.cs`: two handlers appending actions `ProfileUpdated` and `ComplianceUpdated` through `IPartnerActivityLogRepository`
- [x] 5.2 `Contacts/Events/ContactUpdateActivityLogHandler.cs` appending action `Updated`
- [x] 5.3 `Campaigns/Events/CampaignUpdateActivityLogHandler.cs` appending action `Updated`
- [x] 5.4 `Projects/Events/ProjectUpdateActivityLogHandler.cs` appending action `Updated`
- [x] 5.5 `Tasks/Events/TaskUpdateActivityLogHandler.cs` appending action `Updated`

## 6. Application — wire the six command handlers

- [x] 6.1 `UpdatePartnerCommandHandler`: inject the probe, call it after the setters, pass the result to `RecordProfileUpdated`, then `UpdateAsync`
- [x] 6.2 `UpdatePartnerComplianceCommandHandler`: same, calling `RecordComplianceUpdated`
- [x] 6.3 `UpdateContactCommandHandler`
- [x] 6.4 `UpdateCampaignCommandHandler`
- [x] 6.5 `UpdateProjectCommandHandler`
- [x] 6.6 `UpdateTaskCommandHandler`

## 7. Tests — the seam

- [x] 7.1 `Talim.Erp.Srm.Infrastructure.IntegrationTests`: a changed scalar is reported by name; an unchanged one is not; an untouched aggregate reports nothing
- [x] 7.2 An owned-value-object-only change reports an empty list (asserting the documented blindness, so a future improvement changes a test deliberately rather than by surprise)
- [x] 7.3 A collection-only change reports an empty list
- [x] 7.4 A mixed edit reports the scalar it can see

## 8. Tests — the suppression rule, per aggregate

- [x] 8.1 `Talim.Erp.Srm.Domain.UnitTests`: detected list empty from the start → the event is raised with no field names
- [x] 8.2 Detected list non-empty but emptied by exclusion → no event is raised
- [x] 8.3 Detected list partly excluded → the event is raised naming only the remainder
- [x] 8.4 Repeat 8.1–8.3 for each of Partner (both methods), Contact, Campaign, Project and Task, asserting each aggregate's own excluded field by name — this is what catches a copy-pasted deny-list

## 9. Tests — handlers and end-to-end behaviour

- [x] 9.1 `Talim.Erp.Srm.Application.UnitTests`: each handler appends exactly one row with the expected action and a description naming the fields
- [x] 9.2 An edit changing only the manager/assignee/partner link produces the specific row and no `Updated` row
- [x] 9.3 An edit changing only an owned value object produces one `Updated` row with the generic description
- [x] 9.4 A mixed edit produces both the specific row and the `Updated` row
- [x] 9.5 No field value appears in any description — assert against an edit that changes a bank account, an e-mail and a phone number
- [x] 9.6 More than five changed fields produces five names plus a remainder count
- [x] 9.7 `Talim.Erp.Srm.Infrastructure.IntegrationTests`: the edit and its log row commit in one transaction (drive the handler directly and call `context.SaveChangesAsync()` — `EfRepository.SaveChangesAsync` only stages)

## 10. Verify

- [x] 10.1 `dotnet build Talim.Erp.slnx` clean — zero warnings (`TreatWarningsAsErrors=true`)
- [x] 10.2 `dotnet test Talim.Erp.slnx` all green
- [x] 10.3 Confirm the five activity tabs render the new actions with derived labels ("Profile Updated", "Compliance Updated", "Updated") without a frontend change
- [x] 10.4 Confirm no catalogue command, no `UpdateDocumentMetadata`, and no permission or migration was touched
