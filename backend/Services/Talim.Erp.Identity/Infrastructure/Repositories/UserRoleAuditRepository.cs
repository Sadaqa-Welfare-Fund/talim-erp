using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Talim.Erp.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Talim.Erp.Identity.Infrastructure.Repositories;

public sealed class UserRoleAuditRepository(IdentityDbContext dbContext) : IUserRoleAuditRepository
{
    private readonly IdentityDbContext _dbContext = dbContext;

    public void Add(UserRoleAuditEntry entry) => _dbContext.UserRoleAuditEntries.Add(entry);

    public async Task<IReadOnlyList<UserRoleAuditEntry>> ListByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
        => await _dbContext.UserRoleAuditEntries
            .AsNoTracking()
            .Where(e => e.UserId == userId)
            .OrderByDescending(e => e.OccurredUtc)
            .ToListAsync(cancellationToken);
}
