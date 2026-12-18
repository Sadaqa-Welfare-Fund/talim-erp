## 1. Confirm the ground before reshaping

- [x] 1.1 Re-run `grep -rn "IFileStorageService" --include="*.cs"` and confirm the only hits are the three files
      in `Shared/Talim.Erp.SharedKernel/Storage/`. The whole "free to reshape" argument rests on this; if a
      consumer has appeared, stop and re-scope
- [x] 1.2 Confirm the AppHost still provisions Azurite with the fixed blob port and data volume, and that the
      gateway still carries `.WithReference(blobs)` — no AppHost edit is planned, so a drift here would surface
      as a runtime failure instead

## 2. The contract

- [x] 2.1 In `IFileStorageService.cs`, add `public sealed record StoredFile(Stream Content, string ContentType)`
      alongside the interface, mirroring `SADAQA.Media`'s `BlobContent`
- [x] 2.2 Reshape `UploadAsync` to `Task<string> UploadAsync(Stream content, string contentType, CancellationToken ct = default)`.
      Document on the member that the returned key is server-generated and that the caller's file name is the
      caller's to store — it is deliberately not a parameter
- [x] 2.3 Reshape `DownloadAsync` to `Task<StoredFile?> DownloadAsync(string storageKey, CancellationToken ct = default)`,
      documenting that null means "no such blob" rather than an error
- [x] 2.4 Add `Task DeleteAsync(string storageKey, CancellationToken ct = default)`, documenting that it is
      idempotent and why the compensating caller needs it to be
- [x] 2.5 Update the interface's own summary: it currently says implementations "partition stored objects by a
      caller-supplied scope id", which stops being true

## 3. The implementation

- [x] 3.1 `UploadAsync` — generate `{yyyy}/{MM}/{guid:N}` from `TimeProvider`, not `DateTimeOffset.UtcNow`
      (AGENTS.md forbids reading the clock directly in infrastructure). This means `AzureBlobStorageService` takes
      a `TimeProvider`, so `FileStorageServiceExtensions.CreateFileStorageService` must pass one
- [x] 3.2 `UploadAsync` — set `BlobHttpHeaders { ContentType = contentType }` via `BlobUploadOptions` so the
      download can serve what was stored. Rewind the stream to position 0 before uploading, as `SADAQA.Media` does
- [x] 3.3 `UploadAsync` — keep the existing `_containerEnsured` fast path and `CreateIfNotExistsAsync(PublicAccessType.None)`;
      keep an information-level log carrying the storage key (design.md §6 — without it an orphan cannot be
      investigated later)
- [x] 3.4 `DownloadAsync` — switch to `DownloadStreamingAsync`, return `StoredFile` with the blob's recorded
      content type, falling back to `application/octet-stream` when storage reports none. Catch
      `RequestFailedException` with `Status == 404` and return null; do **not** add a separate `ExistsAsync`
      pre-check
- [x] 3.5 `DeleteAsync` — `DeleteIfExistsAsync`, plus a log line carrying the key
- [x] 3.6 Remove the now-unused `Path.GetFileName` sanitising and the `{scopeId}/{guid}_{fileName}` key builder

## 4. Unit tests (`Talim.Erp.SharedKernel.UnitTests`)

- [x] 4.1 The generated key ignores the file name entirely — drive an upload whose "name" would be a traversal
      attempt and assert the key matches `^\d{4}/\d{2}/[0-9a-f]{32}$`. This is the traversal-by-construction claim,
      so assert the shape rather than just "doesn't contain `..`"
- [x] 4.2 Two uploads yield two different keys
- [x] 4.3 The key's year and month come from the injected `TimeProvider`, not from the wall clock — a fake clock
      set to a fixed instant produces that instant's prefix
- [x] 4.4 `CreateFileStorageService` throws when `BlobConnection` is absent, with a message naming the missing
      configuration
- [x] 4.5 Two calls to `CreateFileStorageService` with different container names share one `BlobServiceClient`

## 5. Integration tests against real Azurite

- [x] 5.1 Add `Testcontainers.Azurite` to `Directory.Packages.props` (versions never go in individual `.csproj`
      files — AGENTS.md). Add a `Talim.Erp.SharedKernel.IntegrationTests` project referencing it
- [x] 5.2 Write the fixture following sadaqa's existing Testcontainers convention (as in
      `NotePersistenceTests`/`TaskPersistenceTests`), **not** `Aspire.Hosting.Testing` — that package is not
      referenced anywhere in this repo
- [x] 5.3 Round trip: upload bytes, download by key, assert the bytes are identical **and** the content type
      matches what was supplied
- [x] 5.4 A download for a key that addresses no blob returns null rather than raising
- [x] 5.5 Delete removes the blob: after deleting, the download returns null
- [x] 5.6 Delete is idempotent — deleting the same key twice, and deleting a key never issued, both complete
      without raising
- [x] 5.7 The container is created with no public access

## 6. Verify

- [x] 6.1 `dotnet build` clean — 0 warnings (`TreatWarningsAsErrors=true`)
- [x] 6.2 `dotnet test` all green, including the new Azurite suite
- [x] 6.3 `openspec validate redesign-file-storage-contract --strict`
- [x] 6.4 Re-grep for `IFileStorageService` consumers and confirm the count is still three files — this change
      must not have grown a consumer by accident

## 8. AppHost: unblock the emulator (added during implementation)

- [x] 8.1 Pass `--skipApiVersionCheck` to Azurite inside the existing `RunAsEmulator` block. Without it every
      blob call fails locally with `InvalidHeaderValue`: the SDK negotiates a service API version no released
      Azurite accepts. Development-only by construction — it sits inside the `IsDevelopment()` branch
- [x] 8.2 Verify at runtime, not just at compile time: restart the AppHost and confirm the Storage resource's
      container args actually carry the flag, then confirm a blob call succeeds. `WithArgs` composition order
      against the emulator's own arg-building is not documented, so compiling proves nothing here
      — **Verified.** Container args carry the flag. Probing the running emulator with the SDK's own
      `x-ms-version: 2026-06-06` returns `403 AuthorizationFailure` (version accepted, stopped at auth) where the
      same image without the flag returns `400 InvalidHeaderValue`

## 7. Hand-off note for `add-srm-documents`

- [x] 7.1 Record in that change's design (or as a note in this one's design if it lands first) the three things
      the consumer owns and storage deliberately does not: sniffing the content type before calling
      `UploadAsync`, capping size against the gateway's 10 MB ceiling, and wiring `DeleteAsync` through
      `IPostCommitActions` on removal rather than calling it inline
