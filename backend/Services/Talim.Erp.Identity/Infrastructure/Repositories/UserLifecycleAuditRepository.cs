using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Talim.Erp.Identity.Infrastructure.Repositories;

public sealed class UserLifecycleAuditRepository(IdentityDbContext dbContext) : IUserLifecycleAuditRepository
{
    private readonly IdentityDbContext _dbContext = dbContext;

    public void Add(UserLifecycleAuditEntry entry) => _dbContext.UserLifecycleAuditEntries.Add(entry);

    public async Task<IReadOnlyList<UserLifecycleAuditEntry>> ListByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
        => await _dbContext.UserLifecycleAuditEntries
            .AsNoTracking()
            .Where(e => e.UserId == userId)
            .OrderByDescending(e => e.OccurredUtc)
            .ToListAsync(cancellationToken);
}
