using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Talim.Erp.SharedKernel.Interceptors;
using Talim.Erp.SharedKernel.Persistence;
using Talim.Erp.Srm.Infrastructure.Extensions;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Search;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests.Composition;

/// <summary>
/// Pins the composition the gateway gets from <see cref="SrmModuleExtensions.AddSrmModuleServices"/>, which no
/// capture test exercises (they build the chain by hand). Without the capture interceptor on the context the index
/// would silently stop being maintained; without the participant every SRM write would throw at commit. Precedent:
/// <c>SaveInterceptorDiscoveryTests</c>. No database: only the context's options are resolved, never a connection.
/// </summary>
public sealed class SrmSearchCompositionTests
{
    private static ServiceProvider BuildProvider(IDictionary<string, string?>? settings = null) =>
        BuildServices(settings).BuildServiceProvider();

    private static IServiceCollection BuildServices(IDictionary<string, string?>? settings = null)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
        builder.Configuration["ConnectionStrings:srmdb"] = "Host=localhost;Database=composition-only;Username=x;Password=x";
        builder.Configuration.AddInMemoryCollection(settings ?? new Dictionary<string, string?>());
        builder.Services.AddLogging();
        builder.Services.AddSharedKernelInterceptors();
        builder.AddSrmModuleServices(NullLogger.Instance);
        return builder.Services;
    }

    [Fact]
    public void SrmDbContext_carries_the_capture_interceptor_after_the_shared_ones()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();
        // The options the context is built from. Resolving the context itself would need Wolverine's runtime
        // (DatabaseSettings), which this composition-only provider does not host.
        var options = scope.ServiceProvider.GetRequiredService<DbContextOptions<SrmDbContext>>();

        var interceptors = options
            .FindExtension<CoreOptionsExtension>()!
            .Interceptors!
            .ToList();
        var shared = provider.GetServices<IInterceptor>().ToList();

        Assert.NotEmpty(shared);
        Assert.IsType<SearchChangeCaptureInterceptor>(interceptors[^1]);
        Assert.Single(interceptors.OfType<SearchChangeCaptureInterceptor>());
        Assert.All(shared, s => Assert.Contains(s, interceptors));
        Assert.Contains(interceptors, i => i is SoftDeleteInterceptor);
        Assert.Contains(interceptors, i => i is AuditableEntityInterceptor);
        var captureIndex = interceptors.FindIndex(i => i is SearchChangeCaptureInterceptor);
        Assert.All(shared, s => Assert.True(interceptors.IndexOf(s) < captureIndex));
    }

    [Fact]
    public void Capture_interceptor_is_not_a_global_interceptor()
    {
        using var provider = BuildProvider();

        Assert.DoesNotContain(provider.GetServices<IInterceptor>(), i => i is SearchChangeCaptureInterceptor);
    }

    [Fact]
    public void Search_projection_participant_is_registered()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        Assert.Contains(
            scope.ServiceProvider.GetServices<IPreCommitParticipant>(),
            p => p is SearchProjectionParticipant);
    }

    [Fact]
    public void Search_rebuild_hosted_service_and_rebuilder_are_registered()
    {
        var services = BuildServices();

        // Descriptors, not instances: resolving every IHostedService would need Wolverine's runtime.
        Assert.Contains(
            services,
            d => d.ServiceType == typeof(IHostedService)
                && d.ImplementationType == typeof(SearchIndexRebuildHostedService));
        Assert.Contains(
            services,
            d => d.ServiceType == typeof(ISearchIndexRebuilder)
                && d.ImplementationType == typeof(SearchIndexRebuilder)
                && d.Lifetime == ServiceLifetime.Scoped);
    }

    [Fact]
    public void Search_options_default_and_bind_from_the_Search_section()
    {
        using (var defaults = BuildProvider())
        {
            var options = defaults.GetRequiredService<IOptions<SearchOptions>>().Value;
            Assert.Equal(TimeSpan.FromSeconds(30), options.RebuildInitialDelay);
            Assert.Equal(TimeSpan.FromMinutes(10), options.RebuildDelayAfterStartup);
            Assert.Equal(500, options.RebuildBatchSize);
        }

        using var configured = BuildProvider(new Dictionary<string, string?>
        {
            ["Search:RebuildInitialDelay"] = "00:00:05",
            ["Search:RebuildDelayAfterStartup"] = "00:20:00",
            ["Search:RebuildBatchSize"] = "50",
        });
        var bound = configured.GetRequiredService<IOptions<SearchOptions>>().Value;
        Assert.Equal(TimeSpan.FromSeconds(5), bound.RebuildInitialDelay);
        Assert.Equal(TimeSpan.FromMinutes(20), bound.RebuildDelayAfterStartup);
        Assert.Equal(50, bound.RebuildBatchSize);
    }

    [Fact]
    public void Search_options_reject_a_non_positive_batch_size()
    {
        using var provider = BuildProvider(new Dictionary<string, string?> { ["Search:RebuildBatchSize"] = "0" });

        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<SearchOptions>>().Value);
    }

    [Theory]
    [InlineData("RebuildInitialDelay", "-00:00:01")]
    [InlineData("RebuildDelayAfterStartup", "-00:00:01")]
    [InlineData("RebuildInitialDelay", "1.00:00:01")]
    [InlineData("RebuildDelayAfterStartup", "60.00:00:00")]
    public void Search_options_reject_delays_outside_zero_to_one_day(string key, string value)
    {
        // Above the bound, Task.Delay would throw (past ~49.7 days) outside the per-run error handling and fault
        // the hosted service, stopping the gateway.
        using var provider = BuildProvider(new Dictionary<string, string?> { [$"Search:{key}"] = value });

        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<SearchOptions>>().Value);
    }

    [Fact]
    public void Search_options_accept_the_one_day_bound()
    {
        using var provider = BuildProvider(new Dictionary<string, string?>
        {
            ["Search:RebuildInitialDelay"] = "1.00:00:00",
            ["Search:RebuildDelayAfterStartup"] = "1.00:00:00",
        });

        Assert.Equal(TimeSpan.FromDays(1), provider.GetRequiredService<IOptions<SearchOptions>>().Value.RebuildDelayAfterStartup);
    }
}
