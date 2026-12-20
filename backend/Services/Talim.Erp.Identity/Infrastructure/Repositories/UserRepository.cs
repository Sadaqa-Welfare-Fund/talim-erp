using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.Identity.Infrastructure.Persistence;
using Talim.Erp.SharedKernel.Common;
using Talim.Erp.SharedKernel.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Talim.Erp.Identity.Infrastructure.Repositories;

public sealed class UserRepository(IdentityDbContext dbContext) : EfRepository<IdentityDbContext, User>(dbContext), IUserRepository
{
    private readonly IdentityDbContext _dbContext = dbContext;

    public Task<User?> GetByExternalIdAsync(string externalId, CancellationToken cancellationToken = default) =>
        _dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.ExternalId.Value == externalId, cancellationToken);

    public Task<User?> GetByEmailAsync(string normalizedEmail, CancellationToken cancellationToken = default)
    {
        // "normalized" only lowercases; it does not escape LIKE wildcards. Escape so an email
        // such as "john_doe@example.com" matches literally rather than treating '_' as a wildcard.
        var pattern = normalizedEmail.EscapeLikePattern();
        return _dbContext.Users
            .FirstOrDefaultAsync(u => u.Email != null && EF.Functions.ILike(u.Email, pattern, "\\"), cancellationToken);
    }

    public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

    public Task<User?> GetByIdIncludingDeletedAsync(Guid id, CancellationToken cancellationToken = default) =>
        _dbContext.Users
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

    public Task<User?> GetByExternalIdIncludingDeletedAsync(string externalId, CancellationToken cancellationToken = default) =>
        _dbContext.Users
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.ExternalId.Value == externalId, cancellationToken);

    public async Task<IReadOnlyList<User>> GetByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
    {
        var idList = ids.ToList();
        return await _dbContext.Users
            .IgnoreQueryFilters()
            .Where(u => idList.Contains(u.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<User>> GetByExternalIdsAsync(IEnumerable<string> externalIds, CancellationToken cancellationToken = default)
    {
        var idList = externalIds.ToList();
        return await _dbContext.Users
            .Where(u => idList.Contains(u.ExternalId.Value))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<User>> ListActiveAsync(CancellationToken cancellationToken = default) =>
        await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.IsActive)
            .OrderBy(u => u.Username)
            .ToListAsync(cancellationToken);

    public async Task<(IReadOnlyList<User> Items, int TotalCount)> ListActivePagedAsync(int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Users.AsNoTracking().Where(u => u.IsActive).OrderBy(u => u.Username);
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, totalCount);
    }

    public async Task<(IReadOnlyList<User> Items, int TotalCount)> ListPagedAsync(
        int page, int pageSize, string? search, Guid? roleId, bool includeInactive, CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Users.AsNoTracking();

        if (!includeInactive)
        {
            query = query.Where(u => u.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            // LOWER()+Contains → provider-agnostic case-insensitive substring (works on Postgres + SQLite tests).
            var term = search.Trim().ToLower();
            query = query.Where(u =>
                u.Username.ToLower().Contains(term)
                || (u.Email != null && u.Email.ToLower().Contains(term))
                || (u.FirstName != null && u.FirstName.ToLower().Contains(term))
                || (u.LastName != null && u.LastName.ToLower().Contains(term)));
        }

        if (roleId is Guid rid)
        {
            query = query.Where(u => _dbContext.UserRoles.Any(ur => ur.UserId == u.Id && ur.RoleId == rid));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(u => u.Username)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        return (items, totalCount);
    }

    public async Task<Dictionary<string, User>> GetAllIndexedByExternalIdAsync(CancellationToken cancellationToken = default) =>
        await _dbContext.Users
            .AsNoTracking()
            .ToDictionaryAsync(u => u.ExternalId.Value, cancellationToken);
}
