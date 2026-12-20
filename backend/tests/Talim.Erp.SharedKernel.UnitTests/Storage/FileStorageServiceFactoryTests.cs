using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Talim.Erp.SharedKernel.Storage;

namespace Talim.Erp.SharedKernel.UnitTests.Storage;

/// <summary>
/// The factory's two jobs: fail loudly when storage is not configured, and hand every container the same client.
/// <para>
/// One class on purpose. The shared client is process-wide static state, so these must not interleave with each
/// other — xUnit runs tests within a class sequentially but classes in parallel. Nothing else in this assembly
/// touches blob storage, so the residue this leaves behind is contained.
/// </para>
/// </summary>
public class FileStorageServiceFactoryTests
{
    /// <summary>The Azurite well-known string. Constructing a client does not connect, so no emulator is
    /// needed here — the round trip against a real endpoint is the integration suite's job.</summary>
    private const string DevelopmentStorage = "UseDevelopmentStorage=true";

    private static IConfiguration ConfigurationWith(string? blobConnection)
    {
        var values = new Dictionary<string, string?>();
        if (blobConnection is not null)
        {
            values["ConnectionStrings:BlobConnection"] = blobConnection;
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    [Fact]
    public void A_missing_connection_string_fails_at_construction()
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            FileStorageServiceExtensions.CreateFileStorageService(
                ConfigurationWith(null), "documents", TimeProvider.System, NullLogger<AzureBlobStorageService>.Instance));

        // Names the configuration key, so the failure points at what to set rather than at the call site.
        Assert.Contains("BlobConnection", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>Blank is absent. A configuration source that supplies an empty value would otherwise reach the
    /// client constructor and fail there instead, with a message about parsing rather than about setup.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void A_blank_connection_string_is_treated_as_missing(string blobConnection)
    {
        Assert.Throws<InvalidOperationException>(() =>
            FileStorageServiceExtensions.CreateFileStorageService(
                ConfigurationWith(blobConnection), "documents", TimeProvider.System, NullLogger<AzureBlobStorageService>.Instance));
    }

    [Fact]
    public void Every_container_shares_one_client()
    {
        var first = FileStorageServiceExtensions.GetOrCreateBlobServiceClient(DevelopmentStorage);
        var second = FileStorageServiceExtensions.GetOrCreateBlobServiceClient(DevelopmentStorage);

        Assert.Same(first, second);
    }

    [Fact]
    public void Two_containers_can_be_created_over_the_shared_client()
    {
        var documents = FileStorageServiceExtensions.CreateFileStorageService(
            ConfigurationWith(DevelopmentStorage), "documents", TimeProvider.System, NullLogger<AzureBlobStorageService>.Instance);
        var invoices = FileStorageServiceExtensions.CreateFileStorageService(
            ConfigurationWith(DevelopmentStorage), "invoices", TimeProvider.System, NullLogger<AzureBlobStorageService>.Instance);

        Assert.NotSame(documents, invoices);
        Assert.NotNull(documents);
        Assert.NotNull(invoices);
    }
}
