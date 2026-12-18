using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Application.Contracts.Services;

namespace Talim.Erp.Identity.Infrastructure.Services;

/// <summary>
/// Determines whether a user identified by their external (Keycloak) ID has access to the system.
/// </summary>
public sealed class UserAccessService(IUserRepository userRepository) : IUserAccessService
{
    private readonly IUserRepository _userRepository = userRepository;

    public async Task<bool> CanAccessAsync(string externalUserId, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByExternalIdAsync(externalUserId, cancellationToken);
        return user is { IsActive: true };
    }
}
