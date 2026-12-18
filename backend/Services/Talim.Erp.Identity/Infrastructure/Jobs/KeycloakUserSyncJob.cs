using Talim.Erp.Identity.Application.Contracts.External;
using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.Identity.Domain.ValueObjects;
using Talim.Erp.Identity.Infrastructure.Entities;
using Talim.Erp.Identity.Infrastructure.Options;
using Talim.Erp.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Quartz;

namespace Talim.Erp.Identity.Infrastructure.Jobs;

/// <summary>
/// Mirrors Keycloak users into the local <c>Users</c> table (ADR-0009): each sync run enumerates every Keycloak
/// user and upserts it — creating a row for a new subject and updating an existing one (profile + active state).
/// No baseline role is granted (fail-closed): a mirrored user holds no <c>UserRole</c> until an admin assigns one.
/// </summary>
[DisallowConcurrentExecution]
public sealed class KeycloakUserSyncJob(
    IServiceScopeFactory scopeFactory,
    IOptions<IdentitySyncOptions> options,
    IOptions<KeycloakOptions> keycloakOptions,
    TimeProvider timeProvider,
    ILogger<KeycloakUserSyncJob> logger) : IJob
{
    public const string JobIdentity = "KeycloakUserSyncJob";
    private const string IssueType = "KeycloakUserSync";

    private readonly IServiceScopeFactory _scopeFactory = scopeFactory;
    private readonly IOptions<IdentitySyncOptions> _options = options;
    private readonly IOptions<KeycloakOptions> _keycloakOptions = keycloakOptions;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ILogger<KeycloakUserSyncJob> _logger = logger;

    public async Task Execute(IJobExecutionContext context)
    {
        if (!_keycloakOptions.Value.IsAdminConfigured)
        {
            // The IdP isn't linked yet (no base + admin credentials), so there's nothing to reconcile against.
            // Stay genuinely idle: don't open a scope, don't call the directory client (its HttpClient has no
            // base address while unlinked), don't record a sync-issue row. Resumes automatically once
            // Identity:Keycloak is configured. See KeycloakHealthCheck / IdentitySyncHealthCheck (Degraded).
            _logger.LogDebug("Keycloak is not linked yet — skipping user sync.");
            return;
        }

        var cancellationToken = context.CancellationToken;

        await using var scope = _scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var directoryClient = scope.ServiceProvider.GetRequiredService<IExternalDirectoryClient>();

        var history = new IdentitySyncHistory
        {
            JobName = JobIdentity,
            StartedUtc = _timeProvider.GetUtcNow(),
            CorrelationId = Guid.NewGuid().ToString("N")
        };

        try
        {
            var keycloakUsers = await EnumerateKeycloakUsersAsync(directoryClient, history, cancellationToken);

            var now = _timeProvider.GetUtcNow();
            await UpsertUsersAsync(dbContext, keycloakUsers, now, _logger, cancellationToken);
            await ResolveSyncIssuesAsync(dbContext, now, cancellationToken);

            history.Succeeded = true;
            // Stamp FinishedUtc AFTER processing completes so the timestamp reflects the true end of
            // the sync run, not the start of the orphan/issue phase (which skews the staleness health check).
            history.FinishedUtc = _timeProvider.GetUtcNow();
            dbContext.IdentitySyncHistories.Add(history);

            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Host/scheduler shutdown — not a sync failure. Let Quartz unwind without recording
            // an issue row (a false positive on the dashboard) or trying to persist on a cancelled token.
            throw;
        }
        catch (DbUpdateException ex)
        {
            // Another replica's scheduler inserted the same new user concurrently (unique index on
            // Users.ExternalId). Quartz's in-memory store + [DisallowConcurrentExecution] only serialize within a
            // single node, so under multi-replica scheduling both nodes can enumerate the same users and race the
            // insert. Benign — the row now exists and the next cycle upserts it — so treat it as a no-op instead of
            // recording a false sync-failure/issue row.
            _logger.LogWarning(ex,
                "Keycloak user sync hit a concurrent insert (correlation id {CorrelationId}); treating as benign.",
                history.CorrelationId);
        }
        catch (Exception ex)
        {
            history.Succeeded = false;
            history.ErrorMessage = ex.Message;
            history.FinishedUtc = _timeProvider.GetUtcNow();

            // Discard any uncommitted partial work so the failure record persists cleanly
            // alongside the issue row in a single SaveChanges.
            dbContext.ChangeTracker.Clear();

            // Persist with CancellationToken.None: if the failure stemmed from a slow/cancelled
            // token, we still want the failure record and issue row durably written.
            await RecordSyncIssueAsync(dbContext, ex, _timeProvider.GetUtcNow(), CancellationToken.None);
            dbContext.IdentitySyncHistories.Add(history);
            await dbContext.SaveChangesAsync(CancellationToken.None);

            // Transient infrastructure outages (Keycloak unreachable, slow network) should
            // refire — the next attempt may succeed without operator intervention.
            // Permanent errors (auth misconfiguration, schema drift) should NOT refire;
            // the issue row is already recorded and operators will see it on the dashboard.
            var refireImmediately = IsTransient(ex);

            _logger.Log(
                refireImmediately ? LogLevel.Warning : LogLevel.Error,
                ex,
                "Keycloak user sync job failed with correlation id {CorrelationId} (refire={Refire})",
                history.CorrelationId,
                refireImmediately);

            throw new JobExecutionException(ex, refireImmediately);
        }
    }

    private static bool IsTransient(Exception ex) => ex switch
    {
        HttpRequestException => true,
        TaskCanceledException tce when tce.InnerException is TimeoutException => true,
        TimeoutException => true,
        _ => false
    };

    /// <summary>
    /// Enumerates all Keycloak users via paginated calls to the directory client.
    /// </summary>
    /// <remarks>
    /// KNOWN LIMITATION (pagination stability): Keycloak's /users endpoint does not
    /// guarantee a stable ordering across pages. If users are created or deleted in
    /// Keycloak while this job is paginating, individual users may be skipped or
    /// returned twice. The DisallowConcurrentExecution attribute prevents two
    /// instances of this job racing each other, but writes from outside (admin
    /// console, other apps) can still shift pages mid-scan.
    ///
    /// Mitigation paths when accuracy matters:
    /// - Run this job during a low-write window
    /// - Use Keycloak's events API for incremental sync instead of full enumeration
    /// </remarks>
    private async Task<List<ExternalUser>> EnumerateKeycloakUsersAsync(
        IExternalDirectoryClient directoryClient,
        IdentitySyncHistory history,
        CancellationToken cancellationToken)
    {
        var pageSize = Math.Max(1, _options.Value.PageSize);
        var first = 0;
        var all = new List<ExternalUser>();

        while (true)
        {
            var users = await directoryClient.GetUsersPagedAsync(first, pageSize, cancellationToken);

            foreach (var user in users)
            {
                if (string.IsNullOrWhiteSpace(user.Id))
                {
                    continue;
                }

                history.ProcessedCount++;
                all.Add(user);
            }

            if (users.Count < pageSize)
            {
                break;
            }

            first += pageSize;
        }

        return all;
    }

    /// <summary>
    /// Upserts every enumerated Keycloak user into the local <c>Users</c> table: an unseen subject is created, an
    /// existing one is updated (profile + active state). No role is granted — a mirrored user stays fail-closed
    /// until an admin assigns a <c>UserRole</c>. SaveChanges is deferred to the caller for a single batched write.
    /// </summary>
    private static async Task UpsertUsersAsync(
        IdentityDbContext dbContext,
        IReadOnlyList<ExternalUser> keycloakUsers,
        DateTimeOffset now,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        // Load TRACKED (not AsNoTracking) so UpdateFromSync on an existing row is persisted by the batched save.
        // IgnoreQueryFilters is mandatory: a soft-deleted user Keycloak still returns would otherwise look unseen,
        // be re-created, and violate the unique ExternalId index — dropping the whole batch every cycle. A deleted
        // row is updated instead, and UpdateFromSync keeps it inactive.
        var existing = await dbContext.Users
            .IgnoreQueryFilters()
            .ToDictionaryAsync(u => u.ExternalId.Value, StringComparer.OrdinalIgnoreCase, cancellationToken);

        foreach (var kc in keycloakUsers)
        {
            if (existing.TryGetValue(kc.Id, out var user))
            {
                user.UpdateFromSync(kc.Username, kc.Email, kc.FirstName, kc.LastName, kc.Enabled, now);
            }
            else
            {
                var created = User.Create(ExternalUserId.From(kc.Id), kc.Username, kc.Email, kc.FirstName, kc.LastName, now);
                if (!kc.Enabled)
                {
                    created.Deactivate();
                }

                await dbContext.Users.AddAsync(created, cancellationToken);
            }
        }

        LogOrphans(existing.Values, keycloakUsers, logger);

        // SaveChanges deferred to the caller for a single batched write.
    }

    /// <summary>
    /// Detection only: local active users Keycloak no longer returned. Never deleted automatically — Keycloak's
    /// paging is not stable, so a missing user may be a false positive. Admins remove real orphans with Delete
    /// (Keycloak 404 = already gone = success). Ids only, no emails, in the log.
    /// </summary>
    private static void LogOrphans(IEnumerable<User> localUsers, IReadOnlyList<ExternalUser> keycloakUsers, ILogger logger)
    {
        var returned = keycloakUsers.Select(kc => kc.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var orphanIds = localUsers
            .Where(u => !u.IsDeleted && u.IsActive && !returned.Contains(u.ExternalId.Value))
            .Select(u => u.Id)
            .ToList();

        if (orphanIds.Count > 0)
        {
            logger.LogWarning(
                "Keycloak user sync: {Count} active local user(s) were not returned by Keycloak (not deleted; remove " +
                "them from Team Management if they are gone): {UserIds}",
                orphanIds.Count, string.Join(", ", orphanIds));
        }
    }

    private static async Task ResolveSyncIssuesAsync(IdentityDbContext dbContext, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var unresolved = await dbContext.IdentitySyncIssues
            .Where(issue => issue.IssueType == IssueType && issue.ResolvedUtc == null)
            .ToListAsync(cancellationToken);

        if (unresolved.Count == 0)
        {
            return;
        }

        foreach (var issue in unresolved)
        {
            issue.ResolvedUtc = now;
        }
    }

    private static async Task RecordSyncIssueAsync(IdentityDbContext dbContext, Exception ex, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var issue = await dbContext.IdentitySyncIssues
            .Where(i => i.IssueType == IssueType && i.ResolvedUtc == null)
            .FirstOrDefaultAsync(cancellationToken);

        if (issue is null)
        {
            dbContext.IdentitySyncIssues.Add(new IdentitySyncIssue
            {
                IssueType = IssueType,
                Message = ex.Message,
                Details = ex.ToString(),
                CreatedUtc = now,
                LastOccurredUtc = now
            });
        }
        else
        {
            issue.Message = ex.Message;
            issue.Details = ex.ToString();
            issue.LastOccurredUtc = now;
        }
    }
}
