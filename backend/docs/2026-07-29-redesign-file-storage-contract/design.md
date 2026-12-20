## Context

`Shared/Talim.Erp.SharedKernel/Storage/` holds three files — `IFileStorageService`, `AzureBlobStorageService`,
`FileStorageServiceExtensions` — and a grep confirms the interface name appears nowhere else in the solution. The
infrastructure around them is live: the AppHost provisions Azure Storage with Azurite locally (fixed blob port
27000 plus a data volume, so keys survive a restart), exposes it as `BlobConnection`, and the gateway already
carries `.WithReference(blobs)`.

So this is a contract with working plumbing and no callers — the cheapest possible moment to reshape it, and the
last such moment before SRM Documents becomes its first consumer.

The reference implementation is `SADAQA.Media`'s `IBlobStorageService`. That codebase has **four** blob
implementations (`Media`, `Assets`, `Identity`, plus the near-verbatim copy `Identity` made of `Assets`), and they
are not equal in maturity:

```
              key                     download route            traversal defence
Assets        {ownerId}/{guid}{ext}   /api/.../{kind}/{path}    allow-map + parser
Identity      {externalId}/{guid}{ext} /api/.../{path}          allow-map + parser (2nd copy)
Media         {yyyy}/{MM}/{guid:N}    /api/media/files/{id}     none needed
```

`Media`'s own comment states the difference plainly: because the download route carries a database id rather than
a storage path, *"there's no traversal surface to defend against in the first place."* Assets and Identity each
carry a hand-written path parser rejecting `..`, `\` and `\0` — two copies of the same defence, for a problem
Media designed away.

sadaqa should start where sadaqa arrived, not where it began.

## Goals / Non-Goals

**Goals:**

- A contract the first consumer can actually use: delete exists, downloads carry their content type, reads stream.
- A storage key no client can influence, so traversal is impossible by construction rather than by validation.
- Land it while there are zero consumers, so the reshape costs nothing.

**Non-Goals:**

- Sniffing, compression, size limits, allowed-type policy. All consumer concerns (see Decision 2).
- SAS / direct-to-blob upload. Every byte goes through the API.
- Migrating stored data. Nothing is stored.
- Building an orphan sweeper (Decision 6).
- Serving files. The download *endpoint* — its policy, cache headers, `nosniff`, `Content-Disposition` — belongs
  to the consumer's API slice, not here.

## Decisions

### 1. `UploadAsync(Stream content, string contentType)` → generated key

Drop both `scopeId` and `fileName`.

`fileName` goes because the client should decide nothing about where its bytes land. Today the implementation
applies `Path.GetFileName()` as a defence — which works, but defending is weaker than not exposing. `Media` stores
the original name as an aggregate column and generates the key wholesale; `Identity` learned the same lesson the
harder way and now maps a validated content type to a canonical extension rather than trusting the supplied one,
noting that otherwise *"a filename that disagreed with the validated content type would decide what actually gets
served."*

`scopeId` goes because it was never defined, and both readings are wrong. As an owner id it puts the partner's
identity in the blob path. As a document id it forces the consumer to mint the id before it can store bytes.
Time-partitioning needs neither.

*Alternative considered:* keep owner partitioning (`{ownerId}/{guid}`) to make "erase everything for this partner"
a prefix delete. Rejected — with download by database id, resolving a key already requires the database, so the
consumer's repository can list keys by owner just as easily. The partition buys a shortcut that the read path
never uses, and costs the owner id appearing in the path.

### 2. Storage does not sniff, cap, or compress

`UploadAsync` takes the content type as an argument; it does not derive it.

Sniffing decides *acceptance* — which types this feature allows — and that differs per consumer. `SADAQA.Media`
accepts JPEG/PNG/GIF/WebP/PDF and nothing else; `SADAQA.Assets` accepts PDF/PNG/JPEG plus DOCX/XLSX (ZIP magic
disambiguated by extension, any other ZIP refused outright) and CSV (extension plus a UTF-8/control-character
probe). Two sniffers, two policies, one storage layer. sadaqa keeps them separate for exactly this reason and
says so: Media's sniffer was *"written fresh for this module … deliberately not shared with or extracted from
Assets' FileTypeSniffer."*

The same reasoning excludes compression: `SADAQA.Media` compresses images and passes non-images through
byte-for-byte — a rule it pins with an integration test — and SRM Documents will not compress at all.

### 3. `DownloadAsync` returns `StoredFile?`, streaming

Three changes in one member:

- **Content type alongside the stream.** Without it the consumer's endpoint cannot set `Content-Type`, and having
  it re-derive the type from the key would discard what sniffing established at upload.
- **`null` for a missing blob.** A dangling row is expected, not exceptional. `Media` catches `RequestFailed`
  404 and returns null in a single round trip, explicitly avoiding a separate `ExistsAsync` — *"avoids the extra
  call and a TOCTOU race."*
- **`DownloadStreamingAsync`, not `DownloadToAsync`.** The current code copies the whole blob into a
  `MemoryStream` before returning. At the gateway's 10 MB ceiling that is 10 MB of heap per concurrent download.

The consequence to state rather than discover: a streaming blob is forward-only (`CanSeek == false`), so range
requests cannot be served. `SADAQA.Assets` documents the same trade-off and accepts it. It matters the day
someone wants to seek a video; it does not matter for documents.

### 4. `DeleteAsync`, idempotent

Two call sites need it and neither can exist without it:

```
compensating delete   upload succeeded, the row failed to stage
                      → delete the blob, rethrow

post-commit delete    the consumer removed the record
                      → IPostCommitActions runs the blob delete after COMMIT
```

Idempotence is not a nicety here. The compensating caller is reacting to a failure it cannot fully observe; making
it prove the blob exists first would add a round trip and a race. `DeleteIfExistsAsync` gives it for free.

### 5. The delete gap sadaqa can close and sadaqa could not

`SADAQA.Media`'s delete handler documents a residue it cannot remove:

> *"The only remaining gap is blob delete succeeding but the transaction commit itself then failing … That spans
> two non-transactional stores (Postgres + Blob Storage) and isn't closeable by this ambient transaction; would
> need an outbox/saga to fully eliminate. Not built here."*

sadaqa has the missing piece already: `IPostCommitActions` in the SharedKernel, drained by `TransactionBehavior`
after commit, already used by three Identity handlers.

```
sadaqa                          sadaqa
──────────────────────          ─────────────────────────────
handler: mark deleted           handler: mark deleted
handler: DELETE blob   ←here            postCommit.Enqueue(DELETE blob)
behavior: COMMIT ✘              behavior: COMMIT ✔ → drain → DELETE blob
  → blob gone, row alive                  COMMIT ✘ → blob untouched ✔
```

This change only supplies `DeleteAsync`; wiring it through `IPostCommitActions` belongs to the consumer. It is
recorded here so the consumer's author knows the mechanism exists and why it matters.

### 6. The upload orphan is accepted, not swept

The mirror-image failure has no such fix. On upload the blob must exist *before* the row can reference it, so a
commit failure after a successful upload leaves bytes nothing points at.

sadaqa's exposure is structurally wider than sadaqa's, and worth stating plainly. In sadaqa a repository call
reaches the database, so a `catch` around it sees constraint and concurrency failures. In sadaqa
`EfRepository.SaveChangesAsync` only stages; `TransactionBehavior` flushes and commits *after* the handler
returns. A `catch` inside the handler therefore covers sniffing failures, aggregate guard failures and staging
failures — but never the commit.

sadaqa decided this explicitly, in `DeletePurchaseOrderAttachmentCommandHandler`:

> *"leaves an orphaned blob, which is the same exposure the existing asset-photo upload carries and is accepted:
> **an orphaned blob costs storage, not correctness.**"*

And confirms it by absence: the entire solution contains three background jobs (Keycloak user sync, notification
digest, notification dispatch) and no blob sweeper anywhere.

Adopted here, with two conditions:

- **Log every upload with its key.** All three sadaqa blob services do (`"Uploaded media blob {StorageKey}"`).
  Without it, an orphan cannot be investigated later. This change keeps that logging.
- **Measure before building.** Orphan count is `COUNT(*)` of blobs minus `COUNT(*)` of rows. A sweeper needs a
  grace window (a just-uploaded, not-yet-committed blob looks orphaned), container pagination, and safety against
  in-flight uploads — a real job, not a loop. Build it when the count justifies it.

### 7. `FileStorageServiceExtensions` keeps its shape

The shared-`BlobServiceClient`-per-container factory is already right: one client for connection pooling, a
container name per consumer, and the URI-versus-connection-string branch that all three sadaqa services carry
verbatim (managed identity where shared-key access is disabled, key–value string for Azurite locally). Only the
returned implementation changes.

## Risks / Trade-offs

- **No range requests after switching to streaming** → Accepted, and the trade is stated in Decision 3. Documents
  do not need seeking. Revisit if video is ever stored.

- **Reshaping a contract with no tests behind it** → Mitigated by writing the tests as part of this change rather
  than after. Key generation and the missing-configuration guard are unit-testable; round trip, missing blob and
  delete idempotency need a real blob endpoint, so `Testcontainers.Azurite` is added.

- **The Azurite fixture is new ground for this repo** → sadaqa's integration suites use `Testcontainers.PostgreSql`
  directly and have no Aspire testing harness, so the pattern is familiar even though the module is not.
  `SADAQA.Media` proves the round trip works against real Azurite; its fixture uses `Aspire.Hosting.Testing`,
  which sadaqa does not reference, so the fixture here follows sadaqa's own Testcontainers convention instead.

- **The value evaporates if `add-srm-documents` lands first** → The whole argument is "no consumers, so free".
  Sequencing is the mitigation: this change ships first, or it is no longer cheap.

- **Time-partitioned keys make per-owner erasure a database query rather than a prefix delete** → Accepted per
  Decision 1. The read path already requires the database, so the query exists regardless.

## Migration Plan

None. No stored data, no consumers, no configuration change, no new package for the production code path
(`Azure.Storage.Blobs` is already referenced; `Testcontainers.Azurite` is test-only).

Rollback is a revert.

## Hand-off to `add-srm-documents`

Everything this layer deliberately does not do, which the consumer therefore must. Sourced by re-reading
`SADAQA.Media` end to end rather than from memory, because the parts that bite are the ones nobody writes down.

### Registration

1. **Register as a singleton.** `SADAQA.Media` registers `AddScoped<IBlobStorageService, BlobStorageService>`,
   and because its implementation builds the client in its own constructor, that means **a new
   `BlobServiceClient` per request**. sadaqa's factory shares one client across the process, which only pays off
   if the service holding it is a singleton — and the `_containerEnsured` cache only avoids repeat round trips
   if the instance survives. Do not copy the Scoped registration.

### Persistence (from `MediaFileConfiguration`)

2. **Unique index on the storage key.** `HasIndex(m => m.StorageKey).IsUnique()`. Belt and braces over a
   server-generated GUID — its job is to surface a key-generation bug at the database rather than as two rows
   quietly sharing bytes.
3. **Bound every string column.** Media's widths: `StorageKey` 500, `OriginalFileName` 255, `ContentType` 100,
   `UploadedBy` 64. Free-text columns bound to a domain constant, as `Note.MaxBodyLength` does.
4. **Concurrency token.** Media added `xmin` in a follow-up migration once metadata became editable. If
   `Document` allows `UpdateMetadata`, two concurrent edits need the same treatment — the pattern already exists
   in this repo at `Identity/Infrastructure/Persistence/Configurations/AuthzMapVersionConfiguration.cs`, mapped
   through the core EF fluent API rather than Npgsql's helper.
5. **The soft-delete query filter is already free.** Media declares `HasQueryFilter(m => !m.IsDeleted)` per
   configuration; sadaqa's `SoftDeleteQueryFilterConvention` applies it to every `ISoftDelete` entity
   automatically. Do **not** hand-write it — that is one place sadaqa is already ahead.

### Upload path

6. **Sniff before calling.** `UploadAsync` records the content type verbatim. The consumer determines it from
   the leading bytes — `SADAQA.Assets`' `FileTypeSniffer` is the document reference (PDF/PNG/JPEG; DOCX/XLSX via
   ZIP magic disambiguated by extension, any other ZIP refused outright; CSV via extension plus a
   UTF-8/control-character probe). Never pass a client-supplied multipart header through.
7. **Copy `IFormFile` into an owned `MemoryStream` in the endpoint, before the handler.**
   `UploadMediaFileEndpoint` spends fifteen lines explaining why: ASP.NET Core's buffered multipart stream is a
   `ReferenceReadStream` over shared request state, and seeking it after reading elsewhere throws *"inner stream
   position has changed unexpectedly"*. **This applies here even with one file per request**, because sniffing
   reads the leading bytes and then the upload must seek back to 0. It is the single most likely thing to be
   discovered as a bug rather than read as a note.
8. **Cap the size.** Storage enforces no limit. `RequestValidationMiddleware` already caps every request at
   10 MB on the body stream itself; set the endpoint's `MaxRequestBodySize` to match rather than inventing a
   second number. `AllowFileUploads()` is required on the endpoint either way.

### Download path (from `DownloadMediaFileEndpoint` / `GetAssetMediaEndpoint`)

9. **The response headers are not decoration.** All four, on every download:
   - `Cache-Control: private, max-age=86400` — blob names are immutable per upload, so the bytes for an id never
     change; `private` because it rode in on an authenticated request.
   - `X-Content-Type-Options: nosniff` — stops the browser sniffing a crafted upload into HTML or script.
   - `Content-Disposition: attachment` — **always**, not conditionally. Media and Assets apply it only to PDFs
     and PO attachments because they also serve images inline in galleries; a partner document has no inline
     preview case, so forcing download removes the whole stored-XSS class at no cost.
   - No range processing. The stream is forward-only, so a ranged read cannot seek. Stated so it is a decision
     rather than a later surprise.
10. **Route by database id, never by storage key.** `/api/documents/{id}/content`, resolved through the
    repository. This is the property that makes traversal defence unnecessary; Assets and Identity each
    hand-wrote a path parser because they route by path, and sadaqa's own BFF proxy adds a third place the same
    defence would have to be right (`isValidProxyPath` rejects `..`, `%2e`, `%25`).

### Transaction boundaries

11. **Delete through `IPostCommitActions`, not inline.** Enqueue the `DeleteAsync` so it runs after commit.
    Calling it inline reproduces the gap `SADAQA.Media` documented and could not close — a commit failing after
    the blob is gone leaves a live row pointing at nothing.
12. **Compensate on the upload path, and accept what it cannot reach.** `catch` around the staging call →
    `DeleteAsync` → rethrow. Know that in sadaqa this covers less than it does in sadaqa: `EfRepository.SaveChangesAsync`
    only stages, so the commit happens in `TransactionBehavior` after the handler returns, outside any `catch`
    the handler can write. The residue is accepted (Decision 6); the upload log is what makes it investigable.
13. **A domain event needs a handler in the same change.** The Mediator generator fails the build (MSG0005) on
    an event with no `INotificationHandler`. Media raises `MediaFileUploadedDomainEvent` and
    `MediaFileDeletedDomainEvent` and ships a handler for each. If `Document` raises nothing, that is a valid
    choice — `Note` deliberately raises none — but it cannot raise one without the handler.

## Discovered during implementation

**Azurite lags the blob SDK's API version, and the AppHost is exposed to it.** `Azure.Storage.Blobs` 12.29.1
negotiates service API version `2026-06-06`; no released Azurite (3.35.0, 3.36.0 — the newest published) accepts
it, and the emulator rejects the request outright with `InvalidHeaderValue` rather than degrading. The integration
suite passes `--skipApiVersionCheck`, the escape hatch Azurite names in its own error.

The AppHost's emulator carried no such flag (it set only ports and a data volume), so the first consumer to call
blob storage in local development would have hit exactly this failure. **Fixed here** rather than deferred: the
contract is unusable locally without it, and leaving a known-broken emulator for the next change to discover would
waste the debugging twice. `RunAsEmulator` now also passes `--skipApiVersionCheck`, scoped to development by the
`IsDevelopment()` branch it already sits inside, so real Azure Storage is untouched.

This contradicts the proposal's "Configuration: none. No AppHost edit." — that statement was written before the
version mismatch was known, and the edit is one argument inside an existing development-only block.

Verified at runtime rather than by compiling, because `WithArgs` composition against the emulator's own
arg-building is undocumented. Probing the running emulator with the SDK's version header returns
`403 AuthorizationFailure` — the version was accepted and the request stopped at auth — where the same image
without the flag returns `400 InvalidHeaderValue`.

Two things that verification turned up, both benign, both worth knowing before someone trips on them:

- **`WithArgs` contributes its argument twice.** The container command carries `--skipApiVersionCheck` duplicated
  while every Aspire-supplied argument (`--blobHost`, `--disableProductStyleUrl`, …) appears once, so the
  `RunAsEmulator` configure callback runs more than once while the internal arguments are added by a different,
  once-only path. Harmless for a repeated boolean flag. It would **not** be harmless for a value-bearing argument
  — anything added through this callback should be assumed to arrive twice.
- **The test and the AppHost run different Azurite versions.** The integration suite pins 3.36.0; Aspire's
  emulator resolves 3.35.0. The flag is what makes both work, so the divergence does not currently hide anything
  — but a behaviour that differs across those two versions would pass in test and fail locally, or the reverse.

## Open Questions

None blocking.

One question is deliberately deferred to the consumer rather than answered here: whether a document's bytes may be
replaced in place. Storage supports it trivially (delete the old key, upload a new one), but whether the *domain*
allows it is a `Document` decision — `SADAQA.Media` says no, treating everything but the describing fields as
immutable once uploaded.
