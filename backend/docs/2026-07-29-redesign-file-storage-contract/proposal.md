## Why

`Talim.Erp.SharedKernel/Storage/` already holds an `IFileStorageService`, an Azure Blob implementation and a
factory extension — and **not one line of the codebase consumes any of them**. The AppHost provisions Azurite and
the gateway already carries `.WithReference(blobs)`, so the plumbing is live; only the contract is unused.

That is the moment to fix it, because the contract as written cannot support the first consumer. SRM Documents is
next, and five separate properties of the current shape block it:

| gap | consequence |
|---|---|
| no `Delete` | a failed write cannot compensate; a deleted document's bytes can never be removed |
| `DownloadAsync` returns a bare `Stream` | no content type, so the bytes cannot be served back correctly |
| `DownloadToAsync` into a `MemoryStream` | a 10 MB upload becomes 10 MB of heap per request |
| the caller's file name is part of the blob path | the client decides part of where its bytes land |
| `scopeId` is undefined | if it is the owner id, the blob path leaks which partner a document belongs to |

Fixing them once, with no consumer to migrate, costs nothing. Fixing them after Documents ships costs a
migration of stored paths.

The target shape is not invented: it is `SADAQA.Media`'s `IBlobStorageService`, the most mature of the four blob
services in that codebase — the only one whose download route carries no path-traversal surface at all, precisely
because the storage key is generated server-side and never leaves the server.

## What Changes

- **BREAKING** — `IFileStorageService.UploadAsync` drops `scopeId` and `fileName` and takes the sniffed content
  type instead. It returns a **fully server-generated** storage key (`{yyyy}/{MM}/{guid:N}`); no part of the key
  derives from client input. The caller's original file name becomes data for the consumer to store in its own
  column, never a path segment.
- **BREAKING** — `DownloadAsync` returns a `StoredFile?` record (stream **plus** content type) instead of a bare
  `Stream`, and returns `null` for a missing blob instead of throwing. It streams via `DownloadStreamingAsync`
  rather than buffering the whole blob into a `MemoryStream`.
- **NEW** — `DeleteAsync(storageKey)`, idempotent. Without it the compensating delete on a failed write and the
  post-commit delete on a removal are both impossible.
- The uploaded blob records its content type in `BlobHttpHeaders`, so a download can serve what was stored.
- The container stays private (`PublicAccessType.None`, already correct) and `CreateIfNotExistsAsync` stays.
- **No consumer changes**, because there are no consumers. This change ships a contract and its implementation
  only.

**Deliberately not in scope:**

- Content-type sniffing. Sniffing decides *whether* a file is acceptable, which is a consumer's policy, not
  storage's. The consumer sniffs and hands storage the result. (`SADAQA.Media` splits it the same way.)
- Compression. Same reason, and SRM Documents will not compress at all.
- SAS / direct-to-blob upload. Every byte goes through the API, which is what the gateway's 10 MB cap and the
  authenticated download endpoint both assume.
- An orphan-blob sweeper. See `design.md` — the residue is accepted and documented, matching the decision
  `SADAQA.Assets` wrote down in `DeletePurchaseOrderAttachmentCommandHandler`.

## Capabilities

### New Capabilities

- `file-storage`: how binary content is stored, addressed, streamed back and removed — the server-generated
  storage key, the private container, the stream-plus-content-type read, and idempotent deletion.

### Modified Capabilities

None. No existing spec describes file storage.

## Impact

**Code (3 files, all in `Shared/Talim.Erp.SharedKernel/Storage/`).**

| File | Change |
|---|---|
| `IFileStorageService.cs` | all three members: two reshaped, one added; add the `StoredFile` record |
| `AzureBlobStorageService.cs` | key generation, `BlobHttpHeaders`, streaming read, 404→null, delete |
| `FileStorageServiceExtensions.cs` | unchanged shape; the shared `BlobServiceClient` and container-name factory stay |

**Consumers: none.** Verified by grep — `IFileStorageService` appears only in its own three files.

**Configuration: none.** `BlobConnection` is already provisioned by the AppHost (Azurite locally, fixed blob port
27000 with a data volume) and already referenced by the gateway. No AppHost edit.

**Packages: none.** `Azure.Storage.Blobs` is already referenced by the SharedKernel.

**Tests.** `Talim.Erp.SharedKernel.UnitTests` covers key generation and the guard behaviour. Round-trip,
missing-blob and delete-idempotency need a real blob endpoint; sadaqa has no Azurite test harness today (its
integration suites use `Testcontainers.PostgreSql` directly, and `Testcontainers.Azurite` is not in
`Directory.Packages.props`), so that package is added and a small fixture introduced. `SADAQA.Media` proves the
approach — it runs the same round trip against real Azurite.

**Risk: low.** Nothing consumes the contract, so nothing can regress. The change is only valuable if it lands
*before* `add-srm-documents`.
