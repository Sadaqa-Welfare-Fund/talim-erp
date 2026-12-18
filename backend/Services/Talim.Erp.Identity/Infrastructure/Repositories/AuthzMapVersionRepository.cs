using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Talim.Erp.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Talim.Erp.Identity.Infrastructure.Repositories;

public sealed class AuthzMapVersionRepository(IdentityDbContext dbContext) : IAuthzMapVersionRepository
{
    private readonly IdentityDbContext _dbContext = dbContext;

    public async Task<AuthzMapVersion> GetTrackedAsync(CancellationToken cancellationToken = default)
    {
        var existing = await _dbContext.AuthzMapVersions.FirstOrDefaultAsync(cancellationToken);
        if (existing is not null)
        {
            return existing;
        }

        var created = AuthzMapVersion.Initial();
        _dbContext.AuthzMapVersions.Add(created);
        return created;
    }
}
