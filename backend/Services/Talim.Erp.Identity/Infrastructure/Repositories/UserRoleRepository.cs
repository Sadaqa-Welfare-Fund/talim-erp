using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Talim.Erp.Identity.Infrastructure.Persistence;
using Talim.Erp.SharedKernel.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Talim.Erp.Identity.Infrastructure.Repositories;

public sealed class UserRoleRepository(IdentityDbContext dbContext)
    : EfRepository<IdentityDbContext, UserRole>(dbContext), IUserRoleRepository
{
    private readonly IdentityDbContext _dbContext = dbContext;

    public async Task<IReadOnlyList<UserRole>> ListByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
        => await _dbContext.UserRoles.Where(ur => ur.UserId == userId).ToListAsync(cancellationToken);

    public Task<UserRole?> GetAsync(Guid userId, Guid roleId, CancellationToken cancellationToken = default)
        => _dbContext.UserRoles.FirstOrDefaultAsync(ur => ur.UserId == userId && ur.RoleId == roleId, cancellationToken);

    public async Task<IReadOnlyList<string>> ListRoleKeysByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
        => await _dbContext.UserRoles
            .Where(ur => ur.UserId == userId)
            .Join(_dbContext.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => r.Key)
            .Distinct()
            .ToListAsync(cancellationToken);

    public Task<bool> AnyByRoleIdAsync(Guid roleId, CancellationToken cancellationToken = default)
        => _dbContext.UserRoles.AnyAsync(ur => ur.RoleId == roleId, cancellationToken);

    public async Task<bool> IsLastActiveHolderAsync(
        Guid userId, string permissionKey, Guid? afterRevokingRoleId = null, CancellationToken cancellationToken = default)
    {
        // (user, role) pairs through which an active (and, via the Users query filter, non-deleted) user holds the key.
        var holders =
            from ur in _dbContext.UserRoles
            join rp in _dbContext.RolePermissions on ur.RoleId equals rp.RoleId
            join p in _dbContext.Permissions on rp.PermissionId equals p.Id
            join u in _dbContext.Users on ur.UserId equals u.Id
            where p.Key == permissionKey && u.IsActive
            select new { ur.UserId, ur.RoleId };

        if (!await holders.AnyAsync(h => h.UserId == userId, cancellationToken))
        {
            return false;
        }

        if (afterRevokingRoleId is Guid revoked
            && await holders.AnyAsync(h => h.UserId == userId && h.RoleId != revoked, cancellationToken))
        {
            return false; // still holds it through another role after the revoke
        }

        return !await holders.AnyAsync(h => h.UserId != userId, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> ListRoleKeysByUserIdsAsync(
        IEnumerable<Guid> userIds, CancellationToken cancellationToken = default)
    {
        var idList = userIds.Distinct().ToList();
        if (idList.Count == 0)
        {
            return new Dictionary<Guid, IReadOnlyList<string>>();
        }

        // One query for the whole page: join assignments to roles, filtered by the page's user ids.
        var pairs = await _dbContext.UserRoles
            .Where(ur => idList.Contains(ur.UserId))
            .Join(_dbContext.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, r.Key })
            .ToListAsync(cancellationToken);

        return pairs
            .GroupBy(p => p.UserId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<string>)g.Select(x => x.Key).Distinct().OrderBy(k => k, StringComparer.Ordinal).ToList());
    }
}
