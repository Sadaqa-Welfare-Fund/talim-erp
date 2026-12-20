using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Logging;

namespace Talim.Erp.SharedKernel.Storage;

/// <summary>
/// Implements <see cref="IFileStorageService"/> over one private Azure Blob Storage container.
/// <para>
/// The container permits no public access, so a blob is never readable by URL from storage directly; every read
/// goes through an authenticated application endpoint that streams it. The storage key is generated here and is
/// only ever resolved server-side — the consumer stores it against its own row and exposes that row's id, not
/// the key.
/// </para>
/// </summary>
public sealed class AzureBlobStorageService(
    BlobServiceClient blobServiceClient,
    string containerName,
    TimeProvider timeProvider,
    ILogger<AzureBlobStorageService> logger) : IFileStorageService
{
    private readonly BlobContainerClient _containerClient = blobServiceClient.GetBlobContainerClient(containerName);
    private readonly string _containerName = containerName;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ILogger<AzureBlobStorageService> _logger = logger;
    private volatile bool _containerEnsured;

    public async Task<string> UploadAsync(
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);

        await EnsureContainerExistsAsync(cancellationToken);

        var storageKey = NewStorageKey(_timeProvider);
        var blobClient = _containerClient.GetBlobClient(storageKey);

        // Rewind rather than assume: a caller that sniffed the leading bytes left the stream mid-read, and
        // uploading from there would store a truncated blob.
        if (content.CanSeek)
        {
            content.Position = 0;
        }

        var options = new BlobUploadOptions
        {
            HttpHeaders = new BlobHttpHeaders { ContentType = contentType },
        };
        await blobClient.UploadAsync(content, options, cancellationToken);

        // Logged at information level on purpose. A commit failing after this point leaves a blob nothing
        // references — an accepted residue (it costs storage, not correctness), but one that cannot be
        // investigated later without a record that the upload happened at all.
        _logger.LogInformation("Uploaded blob {StorageKey} to container {Container}", storageKey, _containerName);
        return storageKey;
    }

    public async Task<StoredFile?> DownloadAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        var blobClient = _containerClient.GetBlobClient(storageKey);

        try
        {
            // One round trip — no separate ExistsAsync, which would cost an extra call and open a TOCTOU race.
            // A missing blob surfaces as a 404 and is caught below.
            var response = await blobClient.DownloadStreamingAsync(cancellationToken: cancellationToken);
            var contentType = response.Value.Details.ContentType;

            return new StoredFile(
                response.Value.Content,
                string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType);
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            return null;
        }
    }

    public async Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        var blobClient = _containerClient.GetBlobClient(storageKey);
        await blobClient.DeleteIfExistsAsync(cancellationToken: cancellationToken);
        _logger.LogInformation("Deleted blob {StorageKey} from container {Container}", storageKey, _containerName);
    }

    /// <summary>
    /// <c>{yyyy}/{MM}/{guid:N}</c>. Time-partitioned so a period's blobs share a prefix; the final segment is a
    /// fresh GUID so two uploads never collide and a key is never reused. The clock comes from
    /// <see cref="TimeProvider"/> rather than <c>DateTimeOffset.UtcNow</c> — reading it directly is forbidden
    /// outside the composition root, and it makes the prefix deterministic under test.
    /// <para>
    /// <c>internal static</c> rather than private so the shape of the key is directly testable without a blob
    /// endpoint. The claim it carries — that no part of the key derives from client input, which is what makes
    /// traversal impossible by construction — deserves a test that asserts the shape rather than one that
    /// merely checks a crafted name did not survive.
    /// </para>
    /// </summary>
    internal static string NewStorageKey(TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow();
        return $"{now:yyyy}/{now:MM}/{Guid.NewGuid():N}";
    }

    private async Task EnsureContainerExistsAsync(CancellationToken cancellationToken)
    {
        if (_containerEnsured)
        {
            return;
        }

        await _containerClient.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: cancellationToken);
        _containerEnsured = true;
    }
}
