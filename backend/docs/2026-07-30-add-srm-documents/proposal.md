## Why

SRM has no way to store a file. Every partner relationship produces them — a signed MoU, a registration
certificate, an identity document, a project report — and today the only home for any of them is outside the
system.

The legacy frontend already models this and shows what the shape has to be: a `GlobalDocument` carrying a name, a
category, a size, an uploader and, crucially, an **owner** — `entityType` plus `entityId` pointing at a partner,
a project, a campaign or a contact. That pairing is the whole feature, and it is also the part the legacy got
wrong: two untyped strings, no foreign key, no integrity.

Two things are now in place that were not before:

- `file-storage` (archived) gives SRM a storage contract with a server-generated key, a stream-plus-content-type
  read, and idempotent deletion. It has no consumer; this is it.
- `require-exactly-one-owner-on-note-and-task` established the owner model this aggregate copies — five nullable
  foreign keys, exactly one set, enforced in the aggregate. `Document` is the third aggregate to carry it, and
  the first where the rule was designed in rather than retrofitted.

## What Changes

- **NEW** — `Document` aggregate: a title, an optional description, a document type, **exactly one** owner
  (partner, campaign, project, contact or task), the stored file's metadata, and the uploader. Soft-deletable.
  The describing fields are editable; the bytes and everything derived from them are immutable once uploaded.
- **NEW** — `DocumentType` catalogue: name (unique, case-insensitive), optional description, active flag.
  Curated by an admin at runtime. Copies `ProgramArea`, not `TaskType` — a document type carries guidance for
  whoever curates it ("the signed MoU, not the draft").
- **NEW** — five endpoints: upload (multipart, one file), list (filtered, paged), download content, edit
  metadata, remove. Plus the catalogue's own create/list/get/update, matching every other SRM catalogue.
- **NEW** — `srm:documents.read` / `srm:documents.manage` permission keys.
- Uploads are sniffed by leading bytes and never by the client's multipart header. Documents are stored
  **uncompressed** — a signed contract is the legal artefact, not a resampling candidate.
- Downloads are served by database id, always as an attachment, never inline.

**Not in scope, each for a stated reason:**

- **Expiry.** No precedent exists to copy: `SADAQA` has no expiry field on any aggregate, and neither does sadaqa.
  The legacy carries one, but it drives compliance status, not the file. It belongs to a `Compliance` aggregate
  that references a `DocumentId` — the same split `Note` made when it pushed rating and category out to
  `Feedback`.
- **One-document-per-type slots** (the legacy's upsert on MoU / registration / identity / bank). Also a
  compliance rule, and `SADAQA` implements nothing like it — its two "single" mechanisms are a primary flag on a
  collection and a column on the owner, neither of which is this.
- **Batch upload.** `SADAQA.Media` accepts N files per request with per-file results; that design exists to make
  40 MB of photos work. The gateway caps every request at 10 MB, so the budget does not exist. One file per
  request, N sequential calls from the UI — the `Assets` pattern, which the frontend already follows for asset
  pictures.
- **Compression.** `SADAQA.Media` compresses images and passes non-images through byte-for-byte, pinned by an
  integration test. Documents are the non-image case.
- **Replacing a file in place.** A new file is a new document. `SADAQA.Media` takes the same position: everything
  but the describing fields is immutable once uploaded.

## Capabilities

### New Capabilities

- `document-aggregate`: what a document is — its required core, the exactly-one-owner rule, which fields are
  editable and which are frozen at upload, and retraction as a soft delete.
- `document-persistence`: how it is stored — the owner foreign keys and their restrict-on-delete, the unique
  storage key, column bounds, and the concurrency token behind editable metadata.
- `document-api`: the five endpoints — what upload accepts and refuses, how the list filters, and the headers a
  download must carry.
- `document-type-catalogue`: the curated type list, its uniqueness rule and its active flag.

### Modified Capabilities

- `catalogue-directory`: the aggregated directory gains a `documentType` key. Without it a document type is
  reachable only through the per-catalogue admin endpoint, which carries `srm:catalogues.read` rather than the
  `srm.access` the directory uses — so an ordinary user could not populate the type select an upload requires.
  The restated requirement also names `taskType`, `tag` and the two task SmartEnums, which the directory has
  served since those catalogues shipped but whose enumeration the requirement text had never caught up with.

## Impact

**New code**, following the module's folder-per-aggregate layout:

```
Domain/Documents/              Aggregates/Document.cs, Specifications/
Domain/Catalogues/DocumentTypes/   Aggregates/DocumentType.cs, Specifications/
Application/Features/Documents/    Commands/{Upload,UpdateMetadata,Delete}, Queries/{List,Download}, Mappers/
Application/Features/Catalogues/DocumentTypes/
Api/Endpoints/Documents/, Api/Endpoints/Catalogues/DocumentTypes/
Infrastructure/Persistence/Configurations/, Infrastructure/Repositories/
```

**Touched:** `SrmDbContext` (two `DbSet`s), `SrmPermissions` (one nested class), the SRM module's DI registration
(two repositories, the sniffer, and `IFileStorageService` as a **singleton** — see the design), `SrmApiRoutes`
constants, and one migration.

**Consumes:** `IFileStorageService`, gaining its first caller. The container name is `srm-documents`.

**Depends on:** `redesign-file-storage-contract` (archived). Its design carries a thirteen-point hand-off — DI
lifetime, unique index, column bounds, concurrency token, the `IFormFile` buffering trap, the four response
headers, routing by id, both transaction boundaries, and the domain-event rule. That list is the implementation
brief for this change, not background reading.

**Frontend: none.** Backend only; the UI is a separate change.

**Risk: moderate.** The aggregate and catalogue are well-trodden ground in this module. The new ground is the
upload path — multipart handling, sniffing, and the two transaction boundaries where blob storage and Postgres
disagree.
