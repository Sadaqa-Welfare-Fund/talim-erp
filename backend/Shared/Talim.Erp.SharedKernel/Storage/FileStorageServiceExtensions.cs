using Azure.Identity;
using Azure.Storage.Blobs;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Talim.Erp.SharedKernel.Storage;

public static class FileStorageServiceExtensions
{
    private static BlobServiceClient? _sharedClient;
    private static readonly object Lock = new();

    /// <summary>
    /// Creates an <see cref="IFileStorageService"/> backed by Azure Blob Storage for the given container.
    /// A single <see cref="BlobServiceClient"/> is shared across all modules for efficient connection
    /// pooling. Requires the <c>BlobConnection</c> connection string (provisioned by the AppHost via the
    /// Azure Storage / Azurite resource). Call from a module that needs file storage, e.g.
    /// <c>builder.Services.AddSingleton(sp =&gt; FileStorageServiceExtensions.CreateFileStorageService(
    /// builder.Configuration, "invoices", TimeProvider.System, sp.GetRequiredService&lt;ILogger&lt;AzureBlobStorageService&gt;&gt;()));</c>
    /// </summary>
    public static IFileStorageService CreateFileStorageService(
        IConfiguration configuration,
        string containerName,
        TimeProvider timeProvider,
        ILogger<AzureBlobStorageService> logger)
    {
        var blobConnection = configuration.GetConnectionString("BlobConnection");
        if (string.IsNullOrWhiteSpace(blobConnection))
        {
            throw new InvalidOperationException(
                "Connection string 'BlobConnection' is required. Provision Azure Blob Storage (or the Azurite emulator) on the gateway via the AppHost.");
        }

        var client = GetOrCreateBlobServiceClient(blobConnection);
        return new AzureBlobStorageService(client, containerName, timeProvider, logger);
    }

    /// <summary>
    /// One client for the whole process, so every container shares its connection pool.
    /// <para>
    /// <c>internal</c> so the sharing itself is directly testable — it is a stated requirement, not an
    /// incidental optimisation. Note the assumption it encodes: the <em>first</em> connection value wins, so
    /// this is correct only while every consumer reads the same <c>BlobConnection</c>. Serving two storage
    /// accounts would need a keyed cache, not this field.
    /// </para>
    /// </summary>
    internal static BlobServiceClient GetOrCreateBlobServiceClient(string connectionString)
    {
        if (_sharedClient is not null)
        {
            return _sharedClient;
        }

        lock (Lock)
        {
            _sharedClient ??= CreateClient(connectionString);
        }

        return _sharedClient;
    }

    /// <summary>
    /// Two shapes arrive here and only one is a connection string.
    /// <para>
    /// Where Aspire provisions identity-based storage (shared-key access disabled), the value it injects is just
    /// the blob service URI — there is no account key, and <c>BlobServiceClient(string)</c> would try to parse
    /// that URI as <c>key=value</c> pairs and throw <c>FormatException</c>. When the value is an absolute
    /// http(s) URI, authenticate with the managed identity instead. Locally, Azurite hands over a real
    /// <c>key=value</c> connection string, which the string constructor handles.
    /// </para>
    /// </summary>
    private static BlobServiceClient CreateClient(string connectionString) =>
        Uri.TryCreate(connectionString, UriKind.Absolute, out var serviceUri)
        && (serviceUri.Scheme == Uri.UriSchemeHttp || serviceUri.Scheme == Uri.UriSchemeHttps)
            ? new BlobServiceClient(serviceUri, new DefaultAzureCredential())
            : new BlobServiceClient(connectionString);
}
