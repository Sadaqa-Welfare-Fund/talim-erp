using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Application.Contracts.Services;
using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Talim.Erp.SharedKernel.Identity;
using Ardalis.Result;
using Mediator;
using AuthzPermissions = Talim.Erp.Identity.Abstractions.Authorization.Permissions;

namespace Talim.Erp.Identity.Application.Features.Authorization.Commands.RevokeUserRole;

public sealed class RevokeUserRoleCommandHandler(
    IUserRoleRepository userRoleRepository,
    IRoleRepository roleRepository,
    IUserRoleAuditRepository auditRepository,
    ICurrentUserContext currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<RevokeUserRoleCommand, Result>
{
    private readonly IUserRoleRepository _userRoleRepository = userRoleRepository;
    private readonly IRoleRepository _roleRepository = roleRepository;
    private readonly IUserRoleAuditRepository _auditRepository = auditRepository;
    private readonly ICurrentUserContext _currentUser = currentUser;
    private readonly TimeProvider _timeProvider = timeProvider;

    public async ValueTask<Result> Handle(RevokeUserRoleCommand command, CancellationToken cancellationToken)
    {
        var existing = await _userRoleRepository.GetAsync(command.UserId, command.RoleId, cancellationToken);

        // No-op success when the user does not hold the role — revoke is idempotent, and nothing is audited.
        if (existing is null)
        {
            return Result.Success();
        }

        // Never leave the organisation without an access manager (self-revoke included): refuse when this role is the
        // user's only path to authz.manage and nobody else active holds it. Revoking one of several roles that each
        // grant it, or while another manager exists, stays allowed.
        if (await _userRoleRepository.IsLastActiveHolderAsync(
                command.UserId, AuthzPermissions.AuthzManage, afterRevokingRoleId: command.RoleId, cancellationToken))
        {
            return Result.Conflict(UserLifecycleMessages.LastAccessManager);
        }

        await _userRoleRepository.DeleteAsync(existing, cancellationToken);

        // Snapshot the role key for the audit entry (the UserRole row is now gone; the key must survive it).
        var role = await _roleRepository.GetByIdAsync(command.RoleId, cancellationToken);
        _auditRepository.Add(UserRoleAuditEntry.Record(
            command.UserId, command.RoleId, role?.Key ?? string.Empty, UserRoleAuditEntry.Revoked,
            _currentUser.LocalUserId, _timeProvider.GetUtcNow()));

        return Result.Success();
    }
}
