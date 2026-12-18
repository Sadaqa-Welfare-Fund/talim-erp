## Context

SRM stores no files today. `redesign-file-storage-contract` (archived) prepared the ground: a storage contract
with a server-generated key, a stream-plus-content-type read and an idempotent delete, deliberately narrow —
it stores bytes and hands them back, and does not sniff, cap or compress. This change is its first consumer, and
owns everything it left out.

Three sources shape the design, and they are not interchangeable:

```
sadaqa Note        the owner model — five nullable FKs, exactly one set,
                  guarded in the aggregate. Just shipped; Document is the
                  third aggregate to carry it and the first designed with it.

sadaqa ProgramArea the catalogue shape with a description. Most SRM catalogues
                  are Name + IsActive; this one is not, and DocumentType is
                  the second.

SADAQA            two services, two different lessons:
  Media           storage mechanics — generated key, download by id, no
                  traversal surface. Already absorbed into file-storage.
  Assets          document handling — a sniffer that copes with DOCX/XLSX/CSV,
                  no compression, attachment-only responses. Absorbed here.
```

The archived design's thirteen-point hand-off is the implementation brief. It is not repeated here; where a
decision below depends on one of its points, it says so.

## Goals / Non-Goals

**Goals:**

- A document filed against exactly one thing, with the integrity the legacy's `entityType`/`entityId` pair never
  had.
- An upload path that is safe by construction: bytes decide the content type, the storage key owes nothing to the
  client, and the response can never be interpreted as markup.
- A type catalogue an admin curates, that no code reads to decide anything.

**Non-Goals:**

- Expiry, compliance status, verification flags, per-type slots. All judgements *about* documents (Decision 2).
- Batch upload, compression, in-place file replacement (each argued in the proposal).
- Any frontend.
- An orphan-blob sweeper. Inherited decision: the residue costs storage, not correctness.

## Decisions

### 1. Copy `Note`'s owner model exactly, including the task

Five nullable foreign keys, exactly one set, `RequireExactlyOneOwner` in the aggregate, `Restrict` on delete,
each indexed. Not four — a document filed against a task is a real case (the report the task asked for), and the
task's own exactly-one rule means naming a task transitively names a partner, campaign, project or contact.

*Alternative considered:* the legacy's `(entityType, entityId)` string pair. Rejected on the grounds `Note`
already recorded — no referential integrity, no typed joins, and the type column drifts from reality the first
time someone renames a concept.

*Alternative considered:* a link table, allowing a document to be filed against several owners. Rejected as
unasked-for. The legacy never needed it, and it would make "this partner's documents" a join instead of an
index scan. If it is ever wanted, the nullable columns migrate into it without data loss.

### 2. The type is a label; judgements live elsewhere

`DocumentType` carries `Name`, `Description?`, `IsActive` and nothing else. No size cap, no allowed-types list,
no expiry, no singleton flag.

This is the rule `TaskType` states — *"a label an admin curates at runtime, not a SmartEnum (nothing reads it and
decides)"* — and the pressure against it is real, because the legacy does read the category and decide: MoU and
registration certificates are singleton slots whose upload flips a partner's compliance state.

That pressure resolves by putting the judgement where it belongs. `Note` did exactly this once already: it
carries no rating, no category, no incident flag, because *"the legacy schema conflated the two into one table
and paid for it with a score column computed five different ways."* A compliance aggregate referencing a
`DocumentId` is the same split.

*Alternative considered:* `DocumentType.Kind` pointing at a closed `SmartEnum` (`Document` | `Image`) that
decides sniffer, compression and cap. Deferred, not rejected. It buys nothing while there is one policy for
everything, and if image-specific handling ever arrives, the classification can be **derived** from the sniffed
content type rather than stored — which is what `SADAQA.Media`'s `MediaTypeClassifier` does, and its reasoning is
worth keeping: *"never stored — a stored classification would be a second source of truth that could drift from
the actual sniffed content type."*

### 3. `UploadedByUserId` is its own column, not the audit `CreatedBy`

A `Guid`, required, no foreign key, verified through `IUserDirectory` — the shape `Note.AuthorUserId` uses.

The criterion is `Note`'s: does anything read it and *decide*? Here, yes — the list filters by uploader, and a
filter is a read that decides. Three further reasons, any one sufficient:

- `CreatedBy` is `string?`. An invariant would rest on a value the class never writes.
- It is null for background work **and** for an authenticated user whose local mirror has not caught up — the
  gateway's provider says so explicitly. Unattributed audit is fine; an unattributable business field is a hole.
- `CreatedBy` records who created the **row**. If a "requested document" flow ever lands (the requester creates
  the record, someone else supplies the file), the two diverge and every row reads wrong.

Both `SADAQA` file aggregates reach the same conclusion independently: `MediaFile` and `PurchaseOrderAttachment`
each declare a required `UploadedBy` despite inheriting audit columns.

**The value comes from the authenticated request** (`ICurrentUserContext.LocalUserId`), not the payload. This
diverges from `Note`, which accepts `AuthorUserId` in the body and so lets a caller write in someone else's name.
It also improves on `SADAQA`, which stamps the raw external subject — forbidden here by the local-Guid-is-canonical
rule.

*Known consequence:* an authenticated user not yet mirrored locally cannot upload. The invite path mirrors before
first login, so this only affects a user who reached Keycloak another way, for at most one sync cycle. Accepted;
the alternative is a nullable uploader, which defeats the filter.

### 4. One policy for every document, and it is Assets' sniffer

PDF, PNG, JPEG, DOCX, XLSX, CSV. No compression. One size bound. Always an attachment.

`SADAQA` has two sniffers and they are not interchangeable: `Media`'s accepts five image-ish types and refuses
office formats outright; `Assets`' handles the document set. The interesting part is what `Assets` does with
archives — DOCX and XLSX share the ZIP signature with every other archive, so the signature is disambiguated by
extension **within a closed set**, and anything else that is a ZIP is refused. The extension never opens a door
by itself; it only chooses between two already behind one.

CSV is honest about its limit, and the code says so: no signature exists, so it is extension plus a UTF-8 and
control-character probe — *"the honest limit of sniffing a text format, and it is why attachments are served with
Content-Disposition: attachment rather than rendered inline."*

Compression is excluded on domain grounds, not performance: a signed agreement is the legal artefact, and
resampling it changes evidence. `SADAQA.Media` reaches the same place from the other direction, passing
non-images through byte-for-byte and pinning it with an integration test.

### 5. The size bound is already decided — do not pick a new number

`RequestValidationMiddleware` caps **every** gateway request at 10 MB, enforced on the body stream itself so a
chunked request cannot slip past. The BFF strips `content-length`, so chunked is exactly what arrives; the
middleware's comment shows this was understood when it was written.

The endpoint's own `MaxRequestBodySize` matches that number as defence in depth. A single file therefore fits in
somewhat under 10 MB once multipart overhead is counted — which is also why batch upload is out of scope:
`SADAQA.Media`'s 40 MB combined budget cannot exist here.

### 6. Two transaction boundaries, and only one of them can be closed

```
UPLOAD                                   REMOVE
  sniff            (nothing stored yet)    mark deleted        (staged)
  store bytes      ← durable now           enqueue blob delete ← post-commit
  stage the row                            COMMIT
  catch → delete bytes → rethrow           drain → delete bytes
  COMMIT ← outside any catch here
```

Removal is closed by `IPostCommitActions`, the mechanism `SADAQA.Media` lacked — its delete handler documents the
gap and gives up on it: *"isn't closeable by this ambient transaction; would need an outbox/saga to fully
eliminate. Not built here."*

Upload cannot be closed the same way, because the bytes must exist before the row can reference them. The
compensating `catch` covers sniffing, aggregate guards and staging — but **not the commit**, which in sadaqa
happens in `TransactionBehavior` after the handler returns. The exposure is wider than `SADAQA`'s, where a
repository call reaches the database inside the `catch`. Accepted, with the upload log as the forensic record.

### 7. Register the storage service as a singleton

`FileStorageServiceExtensions.CreateFileStorageService(configuration, "srm-documents", timeProvider, logger)`,
registered `AddSingleton`.

`SADAQA.Media` registers `AddScoped` and builds its client in the constructor, which means a new
`BlobServiceClient` per request. sadaqa's factory shares one client across the process — which only pays off if
the holder outlives a request, and the container-existence cache only avoids repeat round trips for the same
reason.

### 8. Route by document id; the storage key never leaves the server

`GET /api/documents/{id}/content`, resolved through the repository. This is what makes traversal defence
unnecessary rather than merely correct — `SADAQA`'s Assets and Identity each hand-wrote a path parser because
they route by path, and sadaqa's BFF proxy would be a third place the same defence has to be right.

The storage key appears in no route, no DTO and no response.

## Risks / Trade-offs

- **`IFormFile` streams break under seeking** → The highest-probability defect in this change. Sniffing reads the
  leading bytes; the upload then seeks back to zero; ASP.NET Core's buffered multipart stream is a
  `ReferenceReadStream` over shared request state and throws *"inner stream position has changed unexpectedly"*.
  Mitigated by copying into an owned `MemoryStream` in the endpoint before the handler sees it, per hand-off
  point 7. Worth stating twice because the `SADAQA` comment that explains it is framed around multi-file uploads,
  and reads as though single-file requests are safe. They are not.

- **A user whose mirror has not caught up cannot upload** → Decision 3. Narrow, temporary, and a clear error is
  better than an unattributed document. If it proves common, the fix is just-in-time provisioning in the
  resolver, which is its own change.

- **Compliance pressure returns and the catalogue starts growing behaviour** → Decision 2 draws the line;
  `Note`'s history is the precedent for holding it. The moment a field is added because *one* type needs it,
  the aggregate has taken on a judgement.

- **Orphaned bytes when a commit fails after storage** → Inherited and accepted. Costs storage, not correctness.
  Measurable as blob count minus row count before anyone builds a sweeper.

- **Azurite's API-version lag** → Already handled: the AppHost passes `--skipApiVersionCheck`, verified at
  runtime. Noted here because this is the change that will exercise it for the first time.

## Migration Plan

One migration adding `Documents` and `DocumentTypes`. No existing data, no backfill — SRM has never stored a
file.

Rollback is a revert plus dropping the two tables. Any bytes already uploaded would be orphaned by that, which is
acceptable for a feature with no production data.

## Open Questions

None blocking.

Deferred by design: whether a document may be *requested* before it is supplied — the `Requested | Uploaded`
state the SADAQA frontend models in HR and the legacy approximates with a zero-size row. It is a real workflow,
it is the case that would split `CreatedBy` from `UploadedByUserId`, and it needs a state machine rather than a
nullable storage key. Not now.
