using System.Text;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.Azurite;
using Talim.Erp.SharedKernel.Storage;

namespace Talim.Erp.SharedKernel.IntegrationTests;

/// <summary>
/// The storage contract against real Azurite. Everything here is a property of the blob SDK plus the container
/// configuration rather than of code written in this repo — whether a 404 really surfaces as
/// <c>RequestFailedException</c>, whether a delete of nothing really succeeds, whether the content type really
/// survives the round trip. A mocked client would assert only that the code calls what it calls.
/// <para>
/// Follows this repo's Testcontainers convention (as the SRM suites do) rather than <c>Aspire.Hosting.Testing</c>,
/// which is not referenced anywhere here.
/// </para>
/// </summary>
public sealed class AzureBlobStorageServiceTests : IAsyncLifetime
{
    private const string Container = "storage-contract-tests";
    private static readonly DateTimeOffset Now = new(2026, 7, 29, 13, 45, 0, TimeSpan.Zero);

    // Image pinned explicitly, as the SRM suites pin Postgres — the parameterless builder is obsolete, and a
    // floating tag would let a storage-emulator release change what these assertions are testing.
    //
    // --skipApiVersionCheck is required, not incidental. The Azure SDK negotiates a service API version newer
    // than any released Azurite recognises (12.29.1 sends 2026-06-06), and the emulator rejects the request
    // outright with InvalidHeaderValue rather than degrading. The flag is Azurite's own documented escape hatch,
    // named in the error it raises. It relaxes a version handshake, not any behaviour these tests assert — the
    // operations exercised here (put, get, delete, container properties) are unchanged across those versions.
    private readonly AzuriteContainer _azurite =
        new AzuriteBuilder("mcr.microsoft.com/azure-storage/azurite:3.36.0")
            .WithCommand("--skipApiVersionCheck")
            .Build();

    private BlobServiceClient _client = null!;

    public async Task InitializeAsync()
    {
        await _azurite.StartAsync();
        _client = new BlobServiceClient(_azurite.GetConnectionString());
    }

    public async Task DisposeAsync() => await _azurite.DisposeAsync();

    private AzureBlobStorageService CreateService() =>
        new(_client, Container, new FakeTimeProvider(Now), NullLogger<AzureBlobStorageService>.Instance);

    private static MemoryStream Bytes(string content) => new(Encoding.UTF8.GetBytes(content));

    // ── Round trip ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Content_and_its_type_both_survive_the_round_trip()
    {
        var service = CreateService();
        var key = await service.UploadAsync(Bytes("the signed memorandum"), "application/pdf", CancellationToken.None);

        var stored = await service.DownloadAsync(key, CancellationToken.None);

        Assert.NotNull(stored);
        Assert.Equal("application/pdf", stored.ContentType);
        using var reader = new StreamReader(stored.Content);
        Assert.Equal("the signed memorandum", await reader.ReadToEndAsync());
    }

    /// <summary>
    /// The caller may hand over a stream already read past — a sniffer inspects the leading bytes before
    /// deciding the content type. Uploading from that position would store a truncated blob, so the service
    /// rewinds. Asserted here rather than in a unit test because the truncation only shows up in what storage
    /// actually received.
    /// </summary>
    [Fact]
    public async Task A_stream_left_mid_read_is_still_stored_whole()
    {
        var service = CreateService();
        var content = Bytes("%PDF-1.4 the whole document");
        content.Position = 8; // where a sniffer would have left it

        var key = await service.UploadAsync(content, "application/pdf", CancellationToken.None);

        var stored = await service.DownloadAsync(key, CancellationToken.None);
        using var reader = new StreamReader(stored!.Content);
        Assert.Equal("%PDF-1.4 the whole document", await reader.ReadToEndAsync());
    }

    [Fact]
    public async Task Two_uploads_of_the_same_bytes_are_two_independent_blobs()
    {
        var service = CreateService();

        var first = await service.UploadAsync(Bytes("same"), "text/plain", CancellationToken.None);
        var second = await service.UploadAsync(Bytes("same"), "text/plain", CancellationToken.None);

        Assert.NotEqual(first, second);
        Assert.NotNull(await service.DownloadAsync(first, CancellationToken.None));
        Assert.NotNull(await service.DownloadAsync(second, CancellationToken.None));
    }

    // ── Missing blobs ─────────────────────────────────────────────────────────

    /// <summary>A row can outlive the bytes it points at, so this is an expected answer, not an error. The
    /// 404-to-null translation is the part that would break silently if the SDK ever changed.</summary>
    [Fact]
    public async Task An_unknown_key_returns_null_rather_than_raising()
    {
        var service = CreateService();

        Assert.Null(await service.DownloadAsync("2026/07/ffffffffffffffffffffffffffffffff", CancellationToken.None));
    }

    // ── Deletion ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task A_deleted_blob_is_gone()
    {
        var service = CreateService();
        var key = await service.UploadAsync(Bytes("temporary"), "text/plain", CancellationToken.None);

        await service.DeleteAsync(key, CancellationToken.None);

        Assert.Null(await service.DownloadAsync(key, CancellationToken.None));
    }

    /// <summary>
    /// Idempotence is load-bearing: the compensating caller deletes while reacting to a failure it cannot fully
    /// observe, and must not have to prove the blob exists first.
    /// </summary>
    [Fact]
    public async Task Deleting_twice_is_not_an_error()
    {
        var service = CreateService();
        var key = await service.UploadAsync(Bytes("temporary"), "text/plain", CancellationToken.None);

        await service.DeleteAsync(key, CancellationToken.None);
        await service.DeleteAsync(key, CancellationToken.None);
    }

    /// <summary>
    /// The guarantee is scoped to a container that exists, and this makes the precondition explicit rather than
    /// borrowing it from whichever test happened to run first — xUnit fixes no order within a class. Deletion
    /// does not create the container it reads, so an absent one raises; that case is unreachable through the
    /// intended callers, which both follow an upload.
    /// </summary>
    [Fact]
    public async Task Deleting_a_key_that_was_never_issued_is_not_an_error()
    {
        var service = CreateService();
        await service.UploadAsync(Bytes("establishes the container"), "text/plain", CancellationToken.None);

        await service.DeleteAsync("2026/07/00000000000000000000000000000000", CancellationToken.None);
    }

    // ── The container ─────────────────────────────────────────────────────────

    [Fact]
    public async Task The_container_permits_no_public_access()
    {
        var service = CreateService();
        await service.UploadAsync(Bytes("anything"), "text/plain", CancellationToken.None);

        var properties = await _client.GetBlobContainerClient(Container).GetPropertiesAsync();

        Assert.Equal(PublicAccessType.None, properties.Value.PublicAccess);
    }

    /// <summary>The key's shape is asserted in the unit tests; here it only has to be a key storage accepts —
    /// the slashes are prefix separators, not directories, and Azurite has to agree.</summary>
    [Fact]
    public async Task The_generated_key_is_addressable_as_stored()
    {
        var service = CreateService();

        var key = await service.UploadAsync(Bytes("prefixed"), "text/plain", CancellationToken.None);

        Assert.StartsWith("2026/07/", key, StringComparison.Ordinal);
        Assert.NotNull(await service.DownloadAsync(key, CancellationToken.None));
    }

    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
