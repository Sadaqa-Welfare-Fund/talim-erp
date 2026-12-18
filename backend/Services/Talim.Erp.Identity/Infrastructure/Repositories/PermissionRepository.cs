using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Talim.Erp.Identity.Infrastructure.Persistence;
using Talim.Erp.SharedKernel.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Talim.Erp.Identity.Infrastructure.Repositories;

public sealed class PermissionRepository(IdentityDbContext dbContext)
    : EfRepository<IdentityDbContext, Permission>(dbContext), IPermissionRepository
{
    private readonly IdentityDbContext _dbContext = dbContext;

    public Task<Permission?> GetByKeyAsync(string key, CancellationToken cancellationToken = default)
        => _dbContext.Permissions.FirstOrDefaultAsync(p => p.Key == key, cancellationToken);

    public async Task<IReadOnlyList<Permission>> ListByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        return await _dbContext.Permissions
            .AsNoTracking()
            .Where(p => ids.Contains(p.Id))
            .ToListAsync(cancellationToken);
    }
}
