using Talim.Erp.Identity.Application.Contracts.Authorization;

namespace Talim.Erp.Identity.Infrastructure.Authorization;

public interface IPermissionMapCache
{
    ValueTask<PermissionMap> GetAsync(CancellationToken cancellationToken);
    void Invalidate();
}
