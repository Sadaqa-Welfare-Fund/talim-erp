using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Talim.Erp.SharedKernel.Repositories;

namespace Talim.Erp.Identity.Application.Contracts.Persistence;

public interface IRoleRepository : IRepository<Role>, IReadRepository<Role>
{
    Task<Role?> GetByKeyAsync(string key, CancellationToken cancellationToken = default);
}
