using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.SharedKernel.Identity;

namespace Talim.Erp.Identity.Infrastructure.Authorization;

public sealed class AuthorizationContext(ICurrentUserContext currentUser) : IAuthorizationContext
{
    private readonly ICurrentUserContext _currentUser = currentUser;
    public Guid? UserId => _currentUser.LocalUserId;
    public string TenantId => Tenant.Default;
}
