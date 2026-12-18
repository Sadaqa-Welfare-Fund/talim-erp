using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.Identity.Domain.ValueObjects;
using Talim.Erp.Identity.Infrastructure.Options;
using Talim.Erp.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using AuthzOptions = Talim.Erp.Identity.Infrastructure.Options.AuthorizationOptions;

namespace Talim.Erp.Identity.Infrastructure.Services;

/// <summary>
/// Startup task (ADR-0009 C3) that ensures each configured seed admin holds the bootstrap admin role
/// (<see cref="AuthzOptions.BootstrapAdminRole"/>) via a <see cref="UserRole"/>, keyed on the local user UUID.
/// Guards against the C2 lock-out: once the resolver reads <c>UserRole</c>, a user with no assignment has no access.
///
/// The subject path additionally bootstraps a fresh deployment — because the Keycloak <c>sub</c> is known, it
/// provisions a minimal <see cref="User"/> row so the grant can attach before the first directory sync, with no
/// Keycloak admin API call. The email path only grants to already-synced users (no <c>sub</c> to key a new row by).
/// Idempotent; never throws to the caller path that would block boot (the caller wraps it non-fatally).
/// </summary>
public sealed class SeedAccessAdminTask(
    IUserRepository userRepository,
    IRoleRepository roleRepository,
    IUserRoleRepository userRoleRepository,
    IOptions<AccessSeedOptions> seedOptions,
    IOptions<AuthzOptions> authzOptions,
    TimeProvider timeProvider,
    IdentityDbContext dbContext,
    ILogger<SeedAccessAdminTask> logger)
{
    private const string AssignedBy = "system-seed";

    private readonly IUserRepository _userRepository = userRepository;
    private readonly IRoleRepository _roleRepository = roleRepository;
    private readonly IUserRoleRepository _userRoleRepository = userRoleRepository;
    private readonly AccessSeedOptions _seed = seedOptions.Value;
    private readonly AuthzOptions _authz = authzOptions.Value;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly IdentityDbContext _dbContext = dbContext;
    private readonly ILogger<SeedAccessAdminTask> _logger = logger;

    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        var roleKey = _authz.BootstrapAdminRole;
        if (string.IsNullOrWhiteSpace(roleKey))
        {
            _logger.LogWarning("SeedAccessAdminTask: no BootstrapAdminRole configured; nothing to seed.");
            return;
        }

        var role = await _roleRepository.GetByKeyAsync(roleKey, cancellationToken);
        if (role is null)
        {
            // The reconcile step (AuthorizationBootstrapper) should have created this role immediately before.
            // If it is absent the catalog isn't seeded yet — warn and leave boot alone rather than throw.
            _logger.LogWarning(
                "SeedAccessAdminTask: bootstrap admin role '{Role}' not found; skipping seed (catalog not reconciled?).",
                roleKey);
            return;
        }

        // Collect target users, de-duped by ExternalId so subject + email pointing at the same user grant once.
        var targets = new Dictionary<string, User>(StringComparer.OrdinalIgnoreCase);

        await AddSubjectTargetAsync(targets, cancellationToken);
        await AddEmailTargetsAsync(targets, cancellationToken);

        if (targets.Count == 0)
        {
            _logger.LogWarning(
                "SeedAccessAdminTask: no seed admins resolved. Set Access:SeedAdminSubject (or a synced " +
                "Access:SeedAdminEmails entry) before the resolver flips to DB roles, or the deployment locks out.");
            return;
        }

        var granted = 0;
        foreach (var user in targets.Values)
        {
            if (await EnsureAssignmentAsync(user, role, cancellationToken))
            {
                granted++;
            }
        }

        if (granted > 0)
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("SeedAccessAdminTask: ensured {Count} admin assignment(s) for role '{Role}'.", granted, role.Key);
        }
        else
        {
            _logger.LogInformation("SeedAccessAdminTask: all seed admins already hold '{Role}'; nothing to persist.", role.Key);
        }
    }

    private async Task AddSubjectTargetAsync(Dictionary<string, User> targets, CancellationToken cancellationToken)
    {
        var subject = _seed.SeedAdminSubject?.Trim();
        if (string.IsNullOrWhiteSpace(subject))
        {
            return;
        }

        // Including deleted: a deleted seed admin must be skipped — provisioning a placeholder would collide with
        // the deleted row's unique ExternalId, and granting would hand access back to a removed member.
        var user = await _userRepository.GetByExternalIdIncludingDeletedAsync(subject, cancellationToken);
        if (user is { IsDeleted: true })
        {
            _logger.LogWarning(
                "SeedAccessAdminTask: seed admin sub '{Subject}' belongs to a deleted user; skipping. Remove it from " +
                "Access:SeedAdminSubject.",
                subject);
            return;
        }

        if (user is null)
        {
            // Subject is known → provision a minimal placeholder so the grant can attach before the first sync.
            var seedEmail = _seed.SeedAdminEmails.FirstOrDefault(e => !string.IsNullOrWhiteSpace(e))?.Trim();
            user = User.Create(
                ExternalUserId.From(subject),
                username: seedEmail ?? subject,
                email: seedEmail,
                firstName: null,
                lastName: null,
                nowUtc: _timeProvider.GetUtcNow());

            await _userRepository.AddAsync(user, cancellationToken);
            _logger.LogWarning(
                "SeedAccessAdminTask: seed admin sub '{Subject}' not yet synced; provisioned a placeholder User row " +
                "so the grant can attach. A later directory sync fills in the real details.",
                subject);
        }

        targets[user.ExternalId.Value] = user;
    }

    private async Task AddEmailTargetsAsync(Dictionary<string, User> targets, CancellationToken cancellationToken)
    {
        var normalized = _seed.SeedAdminEmails
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Select(e => e.Trim().ToLowerInvariant())
            .ToHashSet(StringComparer.Ordinal);

        if (normalized.Count == 0)
        {
            return;
        }

        // Provider-agnostic case-insensitive match (LOWER() translates on both Postgres and the SQLite tests),
        // avoiding IUserRepository.GetByEmailAsync which uses Npgsql-only ILike. No provisioning here: without a
        // sub there is no stable external id to key a new row by.
        var matches = await _dbContext.Users
            .Where(u => u.Email != null && normalized.Contains(u.Email.ToLower()))
            .ToListAsync(cancellationToken);

        var matchedEmails = matches
            .Where(u => u.Email is not null)
            .Select(u => u.Email!.ToLowerInvariant())
            .ToHashSet(StringComparer.Ordinal);

        foreach (var user in matches)
        {
            targets[user.ExternalId.Value] = user;
        }

        foreach (var missing in normalized.Where(e => !matchedEmails.Contains(e)))
        {
            _logger.LogWarning(
                "SeedAccessAdminTask: seed admin email '{Email}' has no synced local user; skipping (no User row provisioned).",
                missing);
        }
    }

    private async Task<bool> EnsureAssignmentAsync(User user, Role role, CancellationToken cancellationToken)
    {
        var existing = await _userRoleRepository.GetAsync(user.Id, role.Id, cancellationToken);
        if (existing is not null)
        {
            _logger.LogDebug("SeedAccessAdminTask: {UserId} already holds '{Role}'; skipping.", user.Id, role.Key);
            return false;
        }

        await _userRoleRepository.AddAsync(UserRole.Create(user.Id, role.Id), cancellationToken);
        _logger.LogInformation("SeedAccessAdminTask: granted '{Role}' to {UserId} via {By}.", role.Key, user.Id, AssignedBy);
        return true;
    }
}
