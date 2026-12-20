using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using NpgsqlTypes;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Search;

/// <summary>
/// Runs the search index rebuild twice per gateway start: once after <see cref="SearchOptions.RebuildInitialDelay"/>
/// (fills a fresh database quickly) and once <see cref="SearchOptions.RebuildDelayAfterStartup"/> after start (closes
/// the rolling-deploy window, when the previous revision kept writing without change capture). Both delays run on
/// the injected <see cref="TimeProvider"/>.
/// <para>
/// One replica at a time: each run takes the session-level <c>pg_try_advisory_lock(<see cref="RebuildLockKey"/>)</c>
/// on its scope's connection, held for the whole run and released after; a replica that cannot take it skips the
/// run. A failing run is logged and never crashes the host.
/// </para>
/// </summary>
internal sealed class SearchIndexRebuildHostedService(
    IServiceScopeFactory scopeFactory,
    IOptions<SearchOptions> options,
    TimeProvider timeProvider,
    ILogger<SearchIndexRebuildHostedService> logger) : BackgroundService
{
    /// <summary>
    /// The rebuild's session advisory lock, in the single-bigint keyspace (<c>objsubid = 1</c> in <c>pg_locks</c>) —
    /// separate from the per-record <c>(int4, int4)</c> projection locks. The bytes spell <c>"SRMSRCHX"</c>.
    /// Other users of the same bigint space, to check against when choosing or changing a key:
    /// <list type="bullet">
    ///   <item><c>MigrationRunner</c>: FNV-1a 64-bit hashes of each module's DbContext type name;</item>
    ///   <item>Identity's access seeding: <c>0x4155_5448_5A52_4543</c> ("AUTHZREC",
    ///   <c>IdentityModuleExtensions.AdvisoryLockKey</c>);</item>
    ///   <item>Wolverine / Weasel: the durability-agent and schema-migration advisory locks of its Postgres
    ///   persistence (ids chosen by the library).</item>
    /// </list>
    /// A clash would only serialise a rebuild with that other holder. Never change the key while two revisions may
    /// run side by side, or both would rebuild at once (harmless, only wasteful).
    /// </summary>
    public const long RebuildLockKey = 0x53524D5352434858;

    private readonly IServiceScopeFactory _scopeFactory = scopeFactory;
    private readonly SearchOptions _options = options.Value;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ILogger<SearchIndexRebuildHostedService> _logger = logger;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var started = _timeProvider.GetTimestamp();
        try
        {
            await Task.Delay(_options.RebuildInitialDelay, _timeProvider, stoppingToken);
            await RunSafelyAsync("initial", stoppingToken);

            var remaining = _options.RebuildDelayAfterStartup - _timeProvider.GetElapsedTime(started);
            if (remaining > TimeSpan.Zero)
            {
                await Task.Delay(remaining, _timeProvider, stoppingToken);
            }

            await RunSafelyAsync("delayed", stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Host shutting down: a run in flight released its lock in RunOnceAsync's finally.
        }
    }

    private async Task RunSafelyAsync(string run, CancellationToken ct)
    {
        try
        {
            await RunOnceAsync(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Search index rebuild ({Run} run) failed.", run);
        }
    }

    /// <summary>One rebuild under the cross-replica lock.</summary>
    /// <returns><c>false</c> when another replica holds the lock and the run was skipped.</returns>
    internal async Task<bool> RunOnceAsync(CancellationToken ct)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SrmDbContext>();

        // Open explicitly so the session lock and every batch transaction of the rebuild share one connection.
        await db.Database.OpenConnectionAsync(ct);
        try
        {
            var acquired = (await db.Database
                    .SqlQueryRaw<bool>(SearchProjectionSql.TryRebuildLock, LockKey())
                    .ToListAsync(ct))
                .Single();
            if (!acquired)
            {
                _logger.LogInformation("Search index rebuild skipped: another replica holds the rebuild lock.");
                return false;
            }

            try
            {
                var report = await scope.ServiceProvider.GetRequiredService<ISearchIndexRebuilder>().RebuildAsync(ct);
                _logger.LogInformation(
                    "Search index rebuild completed: {Upserted} rows upserted, {Deleted} rows deleted in {Elapsed}.",
                    report.Upserted,
                    report.Deleted,
                    report.Elapsed);
            }
            finally
            {
                await ReleaseLockAsync(db);
            }

            return true;
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    /// <summary>
    /// Releases the rebuild lock without ever throwing, so a failed release cannot mask the rebuild's own exception.
    /// Not cancellable. If the release fails, the lock stays with the physical connection: closing returns it to
    /// the pool, and Npgsql's reset (<c>DISCARD ALL</c>, which drops session advisory locks) is sent lazily on that
    /// connection's next use — so the lock lingers until the connection is reused or pruned from the pool (or is
    /// dropped with it if it is broken). Meanwhile other replicas only skip their runs.
    /// </summary>
    private async Task ReleaseLockAsync(SrmDbContext db)
    {
        try
        {
            await db.Database.ExecuteSqlRawAsync(
                SearchProjectionSql.ReleaseRebuildLock, [LockKey()], CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Search index rebuild: releasing the rebuild lock failed.");
        }
    }

    private static NpgsqlParameter LockKey() => new("key", NpgsqlDbType.Bigint) { Value = RebuildLockKey };
}
