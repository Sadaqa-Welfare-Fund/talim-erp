using Talim.Erp.Identity.Application.Contracts.External;
using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Application.Contracts.Services;
using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.SharedKernel.Exceptions;
using Talim.Erp.SharedKernel.Identity;
using Ardalis.Result;
using Mediator;
using Microsoft.Extensions.Logging;

namespace Talim.Erp.Identity.Application.Features.Users.Commands.ReactivateUser;

/// <summary>
/// Never restores roles: any leftover role (whatever made the user inactive — our deactivate, the Keycloak console,
/// a half-failed deactivate followed by a sync) is revoked and audited <em>before</em> the user is activated, so a
/// reactivated member starts with no access. No seed-admin / last-manager guard: reactivating cannot remove access.
/// </summary>
public sealed class ReactivateUserCommandHandler(
    IUserRepository userRepository,
    IExternalDirectoryClient directoryClient,
    IUserRoleRevoker roleRevoker,
    IUserLifecycleAuditRepository auditRepository,
    ICurrentUserContext currentUser,
    TimeProvider timeProvider,
    ILogger<ReactivateUserCommandHandler> logger)
    : IRequestHandler<ReactivateUserCommand, Result>
{
    private readonly IUserRepository _userRepository = userRepository;
    private readonly IExternalDirectoryClient _directoryClient = directoryClient;
    private readonly IUserRoleRevoker _roleRevoker = roleRevoker;
    private readonly IUserLifecycleAuditRepository _auditRepository = auditRepository;
    private readonly ICurrentUserContext _currentUser = currentUser;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ILogger<ReactivateUserCommandHandler> _logger = logger;

    public async ValueTask<Result> Handle(ReactivateUserCommand command, CancellationToken cancellationToken)
    {
        var user = await _userRepository.GetByIdIncludingDeletedAsync(command.UserId, cancellationToken);
        if (user is null)
        {
            return Result.NotFound(UserLifecycleMessages.NotFound);
        }

        if (user.IsDeleted)
        {
            return Result.Conflict(UserLifecycleMessages.DeletedCannotReactivate);
        }

        if (user.Id == _currentUser.LocalUserId)
        {
            return Result.Conflict(UserLifecycleMessages.Self);
        }

        if (user.IsActive)
        {
            return Result.Success();
        }

        try
        {
            await _directoryClient.SetUserEnabledAsync(user.ExternalId.Value, enabled: true, cancellationToken);
        }
        catch (KeycloakAdminException ex)
        {
            _logger.LogWarning(
                "Reactivate user {UserId}: Keycloak refused with {Status}; body: {Body}", user.Id, (int)ex.Status, ex.Body);
            return Result.Unavailable(UserLifecycleMessages.ForDirectoryFailure(ex));
        }

        var now = _timeProvider.GetUtcNow();
        var actor = _currentUser.LocalUserId;

        await _roleRevoker.RevokeAllAsync(user.Id, actor, now, cancellationToken);
        user.Activate();
        _auditRepository.Add(UserLifecycleAuditEntry.Record(user.Id, UserLifecycleAuditEntry.Reactivated, actor, now));

        return Result.Success();
    }
}
