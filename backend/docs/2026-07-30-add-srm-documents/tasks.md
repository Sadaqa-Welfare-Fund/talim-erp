## 1. The type catalogue

- [x] 1.1 `Domain/Catalogues/DocumentTypes/Aggregates/DocumentType.cs` — copy `ProgramArea`, not `TaskType`:
      `Name` + `Description?` (with `Normalize`) + `IsActive`, `MaxNameLength` and `MaxDescriptionLength` as
      slice-local constants. Document in the summary that the type is a label nothing reads to decide behaviour
- [x] 1.2 Specifications mirroring `ProgramArea`'s: by-name (uniqueness check), by-ids (reference resolution),
      list with the active filter
- [x] 1.3 `IDocumentTypeRepository` + `DocumentTypeRepository` — bespoke per aggregate (AGENTS.md rule 4), never
      a raw `IRepository<T>` at a call site
- [x] 1.4 EF configuration: unique index on `Name`, case-insensitive, matching how the other catalogues do it
- [x] 1.5 Create / list / get / update handlers, validators and endpoints, following the existing catalogue
      slices exactly. Register in the catalogue directory alongside the others
      — the four slices and endpoints shipped; **the directory registration was missed** and was finished
      afterwards. `GetCataloguesEndpoint` had no `documentType` entry, so `?types=documentType` answered 400 and an
      ordinary user (holding `srm.access` but not `srm:catalogues.read`) had no way to populate the type select
      an upload requires

## 2. The Document aggregate

- [x] 2.1 `Domain/Documents/Aggregates/Document.cs` — `SoftDeletableEntity, IAggregateRoot`. Required core:
      title, `DocumentTypeId`, exactly one owner, storage key, original file name, content type, size,
      `UploadedByUserId`. Optional: description, via `Normalize`
- [x] 2.2 `RequireExactlyOneOwner` over the five references, copied from `Note` — including the empty-Guid
      handling, so a payload of only empty ids is refused as naming nothing
- [x] 2.3 `UpdateMetadata(title, description, documentTypeId)` and nothing else. No setter, no method and no
      constructor path reaches the storage key, content type, size, original file name or owner after creation
- [x] 2.4 `Delete(deletedBy, nowUtc)` — idempotent, leaving the original moment and actor untouched when already
      deleted. Take `nowUtc` explicitly; the domain never reads the clock
- [x] 2.5 Decide and record whether creation raises a domain event. If it does, its `INotificationHandler` ships
      in this change — the Mediator generator fails the build (MSG0005) otherwise. `Note` raises none and says
      why; that is a valid answer here too

## 3. Persistence

- [x] 3.1 `DocumentConfiguration` — five owner FKs with `OnDelete(DeleteBehavior.Restrict)`, each indexed,
      copying `NoteConfiguration` line for line
- [x] 3.2 Unique index on `StorageKey` (hand-off 2). Bound every text column from the aggregate's constants
      (hand-off 3): storage key, original file name, content type, title, description
- [x] 3.3 Index `CreatedOnUtc` — the list orders by it and every filtered read pages over that order, the same
      reason `NoteConfiguration` indexes it
- [x] 3.4 `xmin` concurrency token (hand-off 4), since metadata is editable. Mirror
      `Identity/…/AuthzMapVersionConfiguration.cs`, which maps it through the core EF fluent API rather than
      Npgsql's helper
- [x] 3.5 Do **not** hand-write `HasQueryFilter` — `SoftDeleteQueryFilterConvention` already applies it to every
      `ISoftDelete` entity (hand-off 5). Assert this with a test rather than assuming it
- [x] 3.6 `IDocumentRepository` + `DocumentRepository`; two `DbSet`s on `SrmDbContext`; one migration
      — migration `20260729103130_AddDocuments`
- [x] 3.7 List specification carrying every filter, serving both the page and the total — **one** spec, not two.
      Written as "list plus a count-only twin sharing a filter extension", which is `SADAQA.Media`'s shape; sadaqa's
      `NotesListSpecification` is a single spec, because Ardalis `CountAsync` evaluates criteria-only and so
      ignores the paging. Followed the host codebase

## 4. Sniffing

- [x] 4.1 `Application/Common/DocumentFileTypeSniffer.cs`, written fresh for this module rather than shared —
      the same call `SADAQA` makes, and for the same reason: acceptance policy differs per consumer. Port the
      logic from `SADAQA.Assets`' `FileTypeSniffer`
- [x] 4.2 Signatures: PDF, PNG, JPEG. Archive signature disambiguated by extension to DOCX or XLSX, **any other
      archive refused outright** — the signature alone cannot tell an office document from an arbitrary archive
- [x] 4.3 CSV: no signature exists, so extension plus a probe that the leading bytes are valid UTF-8 free of
      control characters other than tab, LF and CR. Copy the reasoning comment; it is what justifies
      attachment-only responses
- [x] 4.4 Always rewind the stream to 0 on exit, whatever the outcome
- [x] 4.5 Unit tests per accepted type, plus: a mislabelled file is stored by its real type; a ZIP without a
      recognised extension is refused; a binary file renamed `.csv` is refused; an empty file is refused

## 5. Upload

- [x] 5.1 Endpoint: `AllowFileUploads()`, `MaxRequestBodySize` matching the gateway's 10 MB ceiling (hand-off 8),
      `Policies("srm:documents.manage")`
- [x] 5.2 **Copy `IFormFile` into an owned `MemoryStream` in the endpoint, before the handler** (hand-off 7).
      This is not a multi-file concern — sniffing seeks, and the multipart stream throws when seeked after being
      read. Highest-probability defect in this change
- [x] 5.3 Take the uploader from `ICurrentUserContext.LocalUserId`, never from the payload. A null local id is a
      clear failure, not a null column
- [x] 5.4 Handler order: verify references → sniff → bound size → store bytes → construct → stage
- [x] 5.5 Compensating delete: `catch` around the staging call → `DeleteAsync` → rethrow. Record in a comment
      that this cannot reach a commit failure, and why (hand-off 12)
- [x] 5.6 Validator: title required and bounded, description bounded, type required, `OwnerCount == 1` with the
      message naming all five alternatives
- [x] 5.7 Register `IFileStorageService` as a **singleton** over container `srm-documents` (hand-off 1)

## 6. Download

- [x] 6.1 `GET /api/documents/{id}/content` — route by document id, resolve the key through the repository
      (hand-off 10). The storage key appears in no route, DTO or response
- [x] 6.2 All four response headers (hand-off 9): `Cache-Control: private, max-age=86400`,
      `X-Content-Type-Options: nosniff`, `Content-Disposition: attachment` **always**, and no range processing
- [x] 6.3 A removed document, an unknown id, and a document whose bytes are missing all yield not-found — the
      last one because `DownloadAsync` returns null rather than raising

## 7. Read, edit, remove

- [x] 7.1 List query, handler and validator: paging, free text over title and description, type ids, the five
      owner ids, uploader ids, upload-date window. Every multi-value filter ORs across ids
- [x] 7.2 `DocumentReferenceNames` + `DocumentReferenceNameResolver`, copying the note pair: one lookup per
      reference for the whole page, never one per row. With exactly-one-owner, four of the five owner lookups are
      always no-ops
- [x] 7.3 Mappers projecting type, owner and uploader as `{ id, name }`. Assert the storage key is absent from
      every DTO
- [x] 7.4 Update-metadata command, validator, handler, endpoint — title, description and type only
- [x] 7.5 Delete command and endpoint; the blob delete goes through `IPostCommitActions`, not inline
      (hand-off 11)
- [x] 7.6 `SrmPermissions.Documents` with `Read` and `Manage`; route constants in the ApiContracts style, with
      the same explanatory summary the other route classes carry

## 8. Tests

- [x] 8.1 Domain: exactly-one-owner across all five (accepted, none, two, empty-ids-only), title required,
      description normalised, metadata update leaves the file untouched, delete idempotent
- [x] 8.2 Domain: assert by reflection that no public surface mutates the storage key, content type, size,
      original file name or owner — the immutability claim is only real if adding a setter breaks a test
- [x] 8.3 Application: reference verification failures each name their own field; the uploader comes from the
      request context; the compensating delete runs when staging throws
- [x] 8.4 Integration: round trip against real Postgres; `Restrict` refuses deleting an owner that has documents;
      the unique storage-key index bites; the soft-delete filter hides a removed document without the query
      asking
- [x] 8.5 Endpoint: the four download headers are present; a mislabelled upload is stored by its sniffed type;
      an oversized request is refused

## 9. Verify

- [x] 9.1 `dotnet build` clean — 0 warnings (`TreatWarningsAsErrors=true`)
- [x] 9.2 `dotnet test` all green
- [x] 9.3 `openspec validate add-srm-documents --strict`
- [ ] 9.4 Exercise against the running AppHost: upload a PDF against a partner, download it back, confirm the
      attachment and nosniff headers, remove it, confirm the blob is gone. This is the first real use of the
      storage contract and of the Azurite `--skipApiVersionCheck` fix
      — **BLOCKED, not skipped.** Two blockers, neither resolvable from here:
      (a) the running gateway predates this change and needs a restart, which lives in the developer's IDE
      debug session rather than in a detached process;
      (b) every endpoint requires a bearer token, and the realm is a remote shared Keycloak reached through an
      interactive SPA client — there is no non-interactive grant to use, and minting one from the confidential
      client's secret against a real organisation's IdP is not something to do unprompted.
      What this leaves unverified is only the HTTP round trip. The response headers it was meant to confirm are
      now asserted directly (8.5), the storage contract has its own Azurite suite, and endpoint registration is
      covered by the gateway already scanning the SRM assembly plus `PermissionKeyConsistencyTests`.
