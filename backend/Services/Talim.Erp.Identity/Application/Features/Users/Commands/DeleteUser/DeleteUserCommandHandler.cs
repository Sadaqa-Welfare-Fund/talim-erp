using Talim.Erp.Identity.Application.Contracts.External;
using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Application.Contracts.Services;
using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.SharedKernel.Exceptions;
using Talim.Erp.SharedKernel.Identity;
using Ardalis.Result;
using Mediator;
using Microsoft.Extensions.Logging;
using AuthzPermissions = Talim.Erp.Identity.Abstractions.Authorization.Permissions;

namespace Talim.Erp.Identity.Application.Features.Users.Commands.DeleteUser;

/// <summary>
/// Same fixed order as deactivate: load (incl. deleted) → guards (self → seed admin → last access manager) → Keycloak
/// delete (404 = already gone = success; it also ends the sessions) → soft delete + role revocation + audit.
/// Deleting an already-deleted member is a no-op success, so a retry after a half-failed delete converges.
/// </summary>
public sealed class DeleteUserCommandHandler(
    IUserRepository userRepository,
    IUserRoleRepository userRoleRepository,
    ISeedAdminPolicy seedAdminPolicy,
    IExternalDirectoryClient directoryClient,
    IUserRoleRevoker roleRevoker,
    IUserLifecycleAuditRepository auditRepository,
    ICurrentUserContext currentUser,
    TimeProvider timeProvider,
    ILogger<DeleteUserCommandHandler> logger)
    : IRequestHandler<DeleteUserCommand, Result>
{
    private readonly IUserRepository _userRepository = userRepository;
    private readonly IUserRoleRepository _userRoleRepository = userRoleRepository;
    private readonly ISeedAdminPolicy _seedAdminPolicy = seedAdminPolicy;
    private readonly IExternalDirectoryClient _directoryClient = directoryClient;
    private readonly IUserRoleRevoker _roleRevoker = roleRevoker;
    private readonly IUserLifecycleAuditRepository _auditRepository = auditRepository;
    private readonly ICurrentUserContext _currentUser = currentUser;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ILogger<DeleteUserCommandHandler> _logger = logger;

    public async ValueTask<Result> Handle(DeleteUserCommand command, CancellationToken cancellationToken)
    {
        var user = await _userRepository.GetByIdIncludingDeletedAsync(command.UserId, cancellationToken);
        if (user is null)
        {
            return Result.NotFound(UserLifecycleMessages.NotFound);
        }

        if (user.IsDeleted)
        {
            return Result.Success();
        }

        if (user.Id == _currentUser.LocalUserId)
        {
            return Result.Conflict(UserLifecycleMessages.Self);
        }

        if (_seedAdminPolicy.IsSeedAdmin(user))
        {
            return Result.Conflict(UserLifecycleMessages.SeedAdmin);
        }

        if (await _userRoleRepository.IsLastActiveHolderAsync(user.Id, AuthzPermissions.AuthzManage, cancellationToken: cancellationToken))
        {
            return Result.Conflict(UserLifecycleMessages.LastAccessManager);
        }

        try
        {
            await _directoryClient.DeleteUserAsync(user.ExternalId.Value, cancellationToken);
        }
        catch (KeycloakAdminException ex)
        {
            _logger.LogWarning(
                "Delete user {UserId}: Keycloak refused with {Status}; body: {Body}", user.Id, (int)ex.Status, ex.Body);
            return Result.Unavailable(UserLifecycleMessages.ForDirectoryFailure(ex));
        }

        var now = _timeProvider.GetUtcNow();
        var actor = _currentUser.LocalUserId;

        user.Delete(actor, now);
        await _roleRevoker.RevokeAllAsync(user.Id, actor, now, cancellationToken);
        _auditRepository.Add(UserLifecycleAuditEntry.Record(user.Id, UserLifecycleAuditEntry.Deleted, actor, now));

        return Result.Success();
    }
}
