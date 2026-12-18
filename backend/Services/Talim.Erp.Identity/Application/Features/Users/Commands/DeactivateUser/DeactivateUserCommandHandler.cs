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

namespace Talim.Erp.Identity.Application.Features.Users.Commands.DeactivateUser;

/// <summary>
/// Order is fixed: load → guards (self → seed admin → last access manager) → Keycloak (outside the DB transaction,
/// which <c>TransactionBehavior</c> opens after the handler returns) → local change + role revocation + audit.
/// No Keycloak call when a guard fails; nothing staged when Keycloak refuses.
/// </summary>
public sealed class DeactivateUserCommandHandler(
    IUserRepository userRepository,
    IUserRoleRepository userRoleRepository,
    ISeedAdminPolicy seedAdminPolicy,
    IExternalDirectoryClient directoryClient,
    IUserRoleRevoker roleRevoker,
    IUserLifecycleAuditRepository auditRepository,
    ICurrentUserContext currentUser,
    TimeProvider timeProvider,
    ILogger<DeactivateUserCommandHandler> logger)
    : IRequestHandler<DeactivateUserCommand, Result>
{
    private readonly IUserRepository _userRepository = userRepository;
    private readonly IUserRoleRepository _userRoleRepository = userRoleRepository;
    private readonly ISeedAdminPolicy _seedAdminPolicy = seedAdminPolicy;
    private readonly IExternalDirectoryClient _directoryClient = directoryClient;
    private readonly IUserRoleRevoker _roleRevoker = roleRevoker;
    private readonly IUserLifecycleAuditRepository _auditRepository = auditRepository;
    private readonly ICurrentUserContext _currentUser = currentUser;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ILogger<DeactivateUserCommandHandler> _logger = logger;

    public async ValueTask<Result> Handle(DeactivateUserCommand command, CancellationToken cancellationToken)
    {
        var user = await _userRepository.GetByIdIncludingDeletedAsync(command.UserId, cancellationToken);
        if (user is null)
        {
            return Result.NotFound(UserLifecycleMessages.NotFound);
        }

        if (user.IsDeleted)
        {
            return Result.Conflict(UserLifecycleMessages.Deleted);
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

        var externalId = user.ExternalId.Value;
        try
        {
            await _directoryClient.SetUserEnabledAsync(externalId, enabled: false, cancellationToken);
            await _directoryClient.LogoutUserAsync(externalId, cancellationToken);
        }
        catch (KeycloakAdminException ex)
        {
            _logger.LogWarning(
                "Deactivate user {UserId}: Keycloak refused with {Status}; body: {Body}", user.Id, (int)ex.Status, ex.Body);
            return Result.Unavailable(UserLifecycleMessages.ForDirectoryFailure(ex));
        }

        var now = _timeProvider.GetUtcNow();
        var actor = _currentUser.LocalUserId;

        user.Deactivate();
        await _roleRevoker.RevokeAllAsync(user.Id, actor, now, cancellationToken);
        _auditRepository.Add(UserLifecycleAuditEntry.Record(user.Id, UserLifecycleAuditEntry.Deactivated, actor, now));

        return Result.Success();
    }
}
