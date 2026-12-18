using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Application.Contracts.Services;
using Talim.Erp.SharedKernel.Identity;

namespace Talim.Erp.Identity.Infrastructure.Services;

/// <summary>
/// Resolves user information by local or external identifiers.
/// Also implements <see cref="IUserExternalIdResolver"/>, <see cref="IUserDirectory"/> and
/// <see cref="IUserDisplayNameDirectory"/> for cross-module use — the first translates between local and
/// external ids, the second answers whether a user reference another module is about to store names somebody
/// real and active, and the third names the users another module's response has to display.
/// </summary>
public sealed class UserLookupService(IUserRepository userRepository, IExternalDirectoryClient directoryClient)
    : IUserLookupService, IUserExternalIdResolver, IUserDirectory, IUserDisplayNameDirectory, IUserEmailDirectory
{
    private readonly IUserRepository _userRepository = userRepository;
    private readonly IExternalDirectoryClient _directoryClient = directoryClient;

    public async Task<string?> GetExternalIdByLocalIdAsync(Guid localUserId, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(localUserId, cancellationToken);
        return user?.ExternalId.Value;
    }

    public async Task<string?> GetDisplayNameByLocalIdAsync(Guid localUserId, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(localUserId, cancellationToken);
        return user?.DisplayName;
    }

    public async Task<bool> IsActiveUserAsync(Guid localUserId, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(localUserId, cancellationToken);
        return user is { IsActive: true };
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, string>> GetDisplayNamesAsync(
        IEnumerable<Guid> localUserIds, CancellationToken cancellationToken = default)
    {
        var distinct = localUserIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinct.Count == 0)
        {
            // Nothing to name — a page whose rows reference no user must cost no query.
            return new Dictionary<Guid, string>();
        }

        var users = await _userRepository.GetByIdsAsync(distinct, cancellationToken);

        // No IsActive filter, deliberately: a record referencing somebody who has since been deactivated must
        // still read back with that person's name. Unknown ids are simply absent — the caller falls back.
        return users.ToDictionary(user => user.Id, user => user.DisplayName);
    }

    public async Task<string?> GetDisplayNameAsync(string userId, CancellationToken cancellationToken = default)
    {
        // Try local first
        var user = await _userRepository.GetByExternalIdAsync(userId, cancellationToken);
        if (user is not null)
        {
            return user.DisplayName;
        }

        // Fall back to Keycloak
        return await _directoryClient.GetUserDisplayNameAsync(userId, cancellationToken);
    }

    public async Task<Guid?> GetLocalIdByExternalIdAsync(string externalUserId, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByExternalIdAsync(externalUserId, cancellationToken);
        return user?.Id;
    }

    public async Task<(string? Email, string? FirstName)> GetUserContactByLocalIdAsync(Guid localUserId, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(localUserId, cancellationToken);
        return user is not null ? (user.Email, user.FirstName) : (null, null);
    }

    /// <inheritdoc />
    public async Task<string?> GetEmailAsync(Guid localUserId, CancellationToken cancellationToken = default)
    {
        // A mirrored Email can genuinely be null (the column is nullable; sync can null it), so "no user" and
        // "user with no address" collapse to the same null — which is the seam's contract: null = no data.
        var (email, _) = await GetUserContactByLocalIdAsync(localUserId, cancellationToken);
        return string.IsNullOrWhiteSpace(email) ? null : email;
    }
}
