> **Updated 2026-07-31 where a task described a rule three later changes moved** — `add-note-task-reference`
> (a task became a fifth owner), `require-exactly-one-owner-on-note-and-task` (naming an owner became
> mandatory) and `derive-note-author-from-current-user` (the author left the payload). The checkboxes still
> record what this change did; only descriptions that would now mislead were corrected. The point-in-time
> version is `openspec/changes/archive/2026-07-29-add-srm-notes`.

# Tasks — add-srm-notes

> **Prerequisite (landed):** `name-srm-user-references` — `UserRefDto`, `UserRefResponse` and
> `IUserDisplayNameDirectory.GetDisplayNamesAsync` already exist, so the author comes back as `{ id, name }`.
>
> Read `backend/AGENTS.md` DO/DON'T + golden rules before scaffolding. Bespoke repository per aggregate; never a
> raw `IRepository<T>` in a handler; never read the clock — inject `TimeProvider` where a time is needed.
>
> **This is the smallest aggregate in the module.** Resist growing it: no title, no category, no rating, no
> follow-up, no domain event, no activity log, no `Update`, no `GET /{id}`. Each absence is a decision recorded
> in `design.md`.
>
> Files to copy from, shape for shape:
> `Domain/Tasks/Aggregates/TaskItem.cs` (factory + guards + `RequireAtMostOneOwner`),
> `Domain/Tasks/Specifications/TaskByIdSpecification.cs` and `TasksListSpecification.cs`,
> `Application/Features/Tasks/Mappers/` (name resolver + names bag + mappers),
> `Api/Endpoints/Tasks/CreateTaskEndpoint.cs` / `ListTasksEndpoint.cs`,
> `Services/Talim.Erp.Identity/Api/Endpoints/Users/RevokeUserRoleEndpoint.cs` (the `NoContent` + `403` shape).

## 1. Domain — aggregate

- [x] 1.1 `Domain/Notes/Aggregates/Note.cs` : `sealed class Note : SoftDeletableEntity, IAggregateRoot`, private ctor, `const int MaxBodyLength = 2000`. Properties with private setters: `{ Body, AuthorUserId, PartnerId?, CampaignId?, ProjectId?, ContactId? }`. **`SoftDeletableEntity`, not `AuditableEntity`** — the first in SRM; check it already carries the four audit columns so the base swap adds `IsDeleted`/`DeletedOnUtc`/`DeletedBy` and nothing is lost
- [x] 1.2 Factory `Create(body, authorUserId, partnerId?, campaignId?, projectId?, contactId?, taskId?)` — the author stays a factory parameter; what changed later is only *where the endpoint reads it from* : `Guard.Against.NullOrWhiteSpace(body)`, trim, `Guard.Against.OutOfRange` on length, `Guard.Against.Default(authorUserId)`. **No `nowUtc` parameter and no domain event** — a note has no lifecycle to announce, and an event without an `INotificationHandler` fails the build with MSG0005
- [x] 1.3 Private `RequireAtMostOneOwner(partnerId, campaignId, projectId, contactId)` called from the factory; throws `BusinessRuleViolationException` naming the combination when two or more are set. Zero is legal. Copy `TaskItem`'s, verbatim where possible
- [x] 1.4 **No `Update` method.** Add an XML comment on the class saying so and why: *"Notes are append-only. Correcting one means retracting it and adding another."* The absence is the rule — a reader arriving later must not read it as an oversight

## 2. Domain — specifications

- [x] 2.1 `Domain/Notes/Specifications/NoteByIdSpecification.cs` : `Where(n => n.Id == id)`, nothing else. **Load through this, never `GetByIdAsync`** — `FindAsync` consults the change tracker before querying, and whether a retracted note comes back from it is a property of EF rather than a decision we made. The XML comment records that reasoning; it is the whole reason the file exists
- [x] 2.2 `Domain/Notes/Specifications/NotesListSpecification.cs` : one spec serving page **and** count. Parameters `(search, IEnumerable<Guid>? authorUserIds, partnerIds, campaignIds, projectIds, contactIds, createdFrom, createdTo, pageNumber, pageSize)`. Search: `Body.ToLower().Contains(term)` — BCL string methods only, no `EF.Functions` (`Domain_layer_has_no_infrastructure_dependencies` enforces it)
- [x] 2.3 Every id filter is **OR within its own list** (`ids.Contains(n.PartnerId!.Value)`) — each is a scalar column, so the cardinality rule written on `PartnersListSpecification` puts them on the OR side. There is no link table here and therefore no AND case
- [x] 2.4 Order `CreatedOnUtc` **descending**, then `Id` descending as a tiebreak so paging is stable when two notes share a timestamp. Paging via `Skip`/`Take` after the order, copying `TasksListSpecification`
- [x] 2.5 **No `IgnoreQueryFilters` anywhere.** The global soft-delete filter is the whole hiding mechanism; a spec that opts out of it would be the one way a retracted note leaks

## 3. Persistence

- [x] 3.1 `Application/Contracts/Persistence/INoteRepository.cs` : `AddAsync`, `DeleteAsync`, `ListAsync(spec, ct)`, `CountAsync(spec, ct)` inherited, plus a by-id read implemented over `NoteByIdSpecification`. Bespoke, per AGENTS.md rule #4. **Named `GetVisibleByIdAsync`, not `GetByIdAsync`** — the base already has `GetByIdAsync<TId>`, so reusing the name would be an overload sitting beside the very method it exists to replace, and a call passing a `Guid` would silently pick one of the two. `ITaskRepository.GetWithTagsAsync` avoids the same collision the same way
- [x] 3.2 `Infrastructure/Persistence/Repositories/NoteRepository.cs` : `EfRepository<Note>` subclass, mirroring `TaskRepository`. Remember `SaveChangesAsync` on the repository only stages — `TransactionBehavior` owns the commit
- [x] 3.3 `Infrastructure/Persistence/Configurations/NoteConfiguration.cs` : `Body` required with `MaxLength(Note.MaxBodyLength)`; `AuthorUserId` required with **no FK** (it names a user in Identity) and indexed; four nullable owner FKs with `DeleteBehavior.Restrict`, each indexed; an index on `CreatedOnUtc` for the default ordering
- [x] 3.4 `SrmDbContext` : `DbSet<Note> Notes`. `OnModelCreating` already calls `ApplySoftDeleteFilters()` (`SrmDbContext.cs:90`) — confirm the filter picks `Note` up rather than adding one by hand
- [x] 3.5 `SrmModuleExtensions` : register `INoteRepository` and the name resolver. The `SoftDeleteInterceptor` is already attached there via `.AddInterceptors(sp.GetServices<IInterceptor>())` — **nothing to add**, verify only
- [x] 3.6 Migration `AddNotes` into `Infrastructure/Persistence/Migrations`, per the AGENTS.md recipe. Inspect the generated file: the four FKs must be `ReferentialAction.Restrict`, and `IsDeleted` must be present and non-nullable. **No `defaultValue` is emitted, and none is wanted** — the table is new, so there are no existing rows to backfill, and every insert goes through EF, which always supplies the value

## 4. Application

- [x] 4.1 `Application/DTOs/NoteDto.cs` : `{ Id, Body, Author (`UserRefDto`), Partner? (`PartnerRefDto`), Campaign? (`CampaignRefDto`), Project? (`ProjectRefDto`), Contact? (`ContactRefDto`), CreatedOnUtc, CreatedBy }` — reuse the existing ref DTOs, add none. **One DTO** — no `NoteListItemDto`, the list returns the note whole
- [x] 4.2 `Application/Features/Notes/Mappers/NoteReferenceNames.cs` + `INoteReferenceNameResolver` + `NoteReferenceNameResolver` — **`Reference`, not `Catalogue`**, unlike its four siblings: a note references no catalogue at all, only a user and an aggregate, and the siblings only tolerate the inaccuracy because they do also hold catalogues. Contents: one lookup per reference for the whole page, skipping the owner lookups no row in the page uses (four of five are skipped for any page whose rows share an owner kind — a note has exactly one owner). Author names via `IUserDisplayNameDirectory`. Copy `TaskCatalogueNameResolver` and delete the catalogue and tag halves
- [x] 4.3 `Application/Features/Notes/Mappers/NoteMappers.cs` (`internal static`) : `ToDto(note, names)`, `ToResponse(dto)`. No `nowUtc` thread — nothing here is time-derived
- [x] 4.4 `Commands/CreateNote` (`ITransactional`) + validator + handler : validator covers body presence/length and the at-most-one-owner rule (stateless); handler verifies the author via `IUserDirectory.IsActiveUserAsync` and the owner id via the matching repository, each failure a `Result.Invalid` naming its field. Copy `CreateTaskCommandHandler`'s `VerifyOwnerAsync` whole
- [x] 4.5 `Commands/RetractNote` (`ITransactional`) + handler : takes the id only — **the actor comes from `ICurrentUserContext.LocalUserId`, never from the payload**. Load via `INoteRepository.GetVisibleByIdAsync` (the specification path); `null` → `Result.NotFound()`; `note.AuthorUserId != actor` → `Result.Forbidden()`; otherwise `DeleteAsync` and `Result.Success()`. `Result` non-generic, so the endpoint can answer 204
- [x] 4.6 The `403` decision, as a comment on the handler: a not-found would conceal a note the caller can already see in the list, so it buys no secrecy and costs readability. This is `sadaqa_erp`'s `DeletePurchaseOrderNoteCommandHandler` reasoning, and the same file to point at
- [x] 4.7 `Queries/ListNotes` + validator + handler : builds one `NotesListSpecification` and uses it for both `ListAsync` and `CountAsync`, so page and total can never disagree. Validator bounds `pageNumber`/`pageSize` only — **no `NotEmpty` on any filter id** (`PagedQueryBoundsTests` constructs every paged query with default ids, and a filter matching nothing is an empty page, not an error)

## 5. API

- [x] 5.1 `ApiContracts/Srm/Constants/NoteApiRoutes.cs` : `Base = "/api/notes"`, `Create`, `List`, `Delete = $"{Base}/{{id}}"`. **No `Get`** — record in a comment that the absence is deliberate and the list carries the whole note
- [x] 5.2 `ApiContracts/Srm/Requests/NoteRequests.cs` : `CreateNoteRequest` (body + exactly one of five owners — the author is **not** a payload field, the endpoint fills it from `ICurrentUserContext.LocalUserId`) and `ListNotesRequest` (`pageNumber`, `pageSize`, `search`, `authorUserIds[]`, `partnerIds[]`, `campaignIds[]`, `projectIds[]`, `contactIds[]`, `createdFrom`, `createdTo`). **No `RetractNoteRequest`** — the id is a route value and the actor is ambient
- [x] 5.3 `ApiContracts/Srm/Responses/NoteResponse.cs` : author as `UserRefResponse`, owners as the existing `PartnerRefResponse` / `CampaignRefResponse` / `ProjectRefResponse` / `ContactRefResponse`. No `deletedBy`, no `deletedOnUtc` — a retracted note is never returned, so the fields would have no reader
- [x] 5.4 `Api/Endpoints/Notes/CreateNoteEndpoint.cs` : `Post(NoteApiRoutes.Create)`, `srm:notes.manage`, `Results<Created<NoteResponse>, ValidationProblem, ProblemHttpResult>`. **`TypedResults.Created` needs a location** and there is no `GET /{id}` to point at — use the collection route, `NoteApiRoutes.List`, rather than inventing a URL that 404s
- [x] 5.5 `Api/Endpoints/Notes/ListNotesEndpoint.cs` : `Get(NoteApiRoutes.List)`, `srm:notes.read`, query-string binding + `PagedResponse<NoteResponse>` — copy `ListTasksEndpoint`
- [x] 5.6 `Api/Endpoints/Notes/RetractNoteEndpoint.cs` : `Delete(NoteApiRoutes.Delete)`, `srm:notes.manage`, `EndpointWithoutRequest<Results<NoContent, ProblemHttpResult>>` — switch `Ok => TypedResults.NoContent()`, `NotFound => result.ToProblem(404)`, `Forbidden => result.ToProblem(403)`, `_ => result.ToProblem()`. **The first `DELETE` in SRM**; the `403` branch is copied from `DeleteRoleEndpoint`
- [x] 5.7 `Tags("Notes")` on all three, with summaries that say what they do — the retract summary must state that only the author may retract
- [x] 5.8 `SrmPermissions.Notes` (`srm:notes.read`, `srm:notes.manage`) + both entries in `SrmPermissionManifest` (`"View notes"`, `"Write and retract notes"`). The architecture test fails on an enforced key that the manifest does not declare

## 6. Tests

- [x] 6.1 `Srm.Domain.UnitTests` — `NoteTests` : create guards on a blank body, an over-length body and a default author; the body is trimmed; two owner references throw `BusinessRuleViolationException`; zero owners is accepted; a note is born not deleted
- [x] 6.2 `Srm.Domain.UnitTests` — `NotesListSpecificationTests` : two author ids OR; the owner filter is direct-only; search is case-insensitive; each date bound reads the right column in the right direction. **The window over real timestamps and the newest-first order moved to `NotePersistenceTests`** — `CreatedOnUtc` is stamped by the audit interceptor on save, so an unsaved fixture carries `default(DateTimeOffset)` and both assertions would have passed on nothing. The integration suite attaches the interceptor and lays the notes out in time deliberately
- [x] 6.3 `Srm.Application.UnitTests` — `NoteHandlerTests` (create half — one class for both commands, the `TaskHandlerTests` shape) : an inactive author and an unknown owner each return `Invalid` naming their field; a note with no owner is rejected
- [x] 6.4 `Srm.Application.UnitTests` — `NoteHandlerTests` (retract half) : the author gets `Ok`; a different user gets **`Forbidden`, not `NotFound`** (assert the status explicitly — this is the decision, and a later "simplification" to 404 must fail a test); an unknown id gets `NotFound`; a null `LocalUserId` gets `Forbidden` rather than throwing
- [x] 6.5 **`Srm.Infrastructure.IntegrationTests` — `NoteSoftDeleteTests`: the load-bearing one.** Retract a note, then assert in a **fresh context** that (a) the list no longer returns it, (b) `IgnoreQueryFilters` still finds the row with `IsDeleted` true and `DeletedOnUtc` stamped, and (c) `INoteRepository.GetVisibleByIdAsync` returns `null`. (c) is what proves the `NoteByIdSpecification` decision holds — a regression to `FindAsync` breaks it and nothing else would. **The suite must attach `SoftDeleteInterceptor` (and `AuditableEntityInterceptor` after it) to the test context by hand**: every other suite here builds its context straight from `DbContextOptionsBuilder`, which for those aggregates only means unstamped audit columns, but here would mean `Remove()` issuing a real SQL DELETE and the whole suite proving nothing
- [x] 6.6 `Srm.Infrastructure.IntegrationTests` — retracting twice: the second retract returns `NotFound`, and the row's original `DeletedOnUtc` is unchanged
- [x] 6.7 `Srm.Infrastructure.IntegrationTests` — `NotePersistenceTests` : a note round-trips with its owner; a partner referenced by a note cannot be deleted (`DbUpdateException` from a **fresh context** — deleting through the tracked one throws `InvalidOperationException` instead, the trap `Tag` hit); the paged total reflects the filter rather than the page
- [x] 6.8 `PagedQueryBoundsTests.ExpectedPagedQueryCount` — bump by one for `ListNotesQuery`

## 7. Verify

- [x] 7.1 `dotnet build Talim.Erp.slnx` — 0 warnings (warnings are errors)
- [x] 7.2 `dotnet test Talim.Erp.slnx` green, including `Talim.Erp.Architecture.Tests` (Domain free of infrastructure; every enforced permission key declared in the manifest)
- [x] 7.3 `openspec validate add-srm-notes --strict`
