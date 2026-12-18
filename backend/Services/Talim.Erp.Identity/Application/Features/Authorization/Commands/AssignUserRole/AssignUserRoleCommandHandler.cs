using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Application.Contracts.Services;
using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Talim.Erp.SharedKernel.Identity;
using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Authorization.Commands.AssignUserRole;

public sealed class AssignUserRoleCommandHandler(
    IUserRepository userRepository,
    IRoleRepository roleRepository,
    IUserRoleRepository userRoleRepository,
    IUserRoleAuditRepository auditRepository,
    ICurrentUserContext currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<AssignUserRoleCommand, Result>
{
    private readonly IUserRepository _userRepository = userRepository;
    private readonly IRoleRepository _roleRepository = roleRepository;
    private readonly IUserRoleRepository _userRoleRepository = userRoleRepository;
    private readonly IUserRoleAuditRepository _auditRepository = auditRepository;
    private readonly ICurrentUserContext _currentUser = currentUser;
    private readonly TimeProvider _timeProvider = timeProvider;

    public async ValueTask<Result> Handle(AssignUserRoleCommand command, CancellationToken cancellationToken)
    {
        var user = await _userRepository.GetByIdAsync(command.UserId, cancellationToken);
        if (user is null)
        {
            return Result.NotFound($"User '{command.UserId}' not found.");
        }

        // An inactive member holds no role (deactivate revoked them all); granting one now would be silently
        // stripped again by reactivate. Deleted users never get here: the filtered load above returns null → 404.
        if (!user.IsActive)
        {
            return Result.Conflict(UserLifecycleMessages.ReactivateBeforeAssign);
        }

        var role = await _roleRepository.GetByKeyAsync(command.RoleKey, cancellationToken);
        if (role is null)
        {
            return Result.NotFound($"Role '{command.RoleKey}' not found.");
        }

        // Idempotent: if the user already holds the role, return success without staging a duplicate.
        // The unique (UserId, RoleId) index is the backstop against a concurrent insert.
        var existing = await _userRoleRepository.GetAsync(command.UserId, role.Id, cancellationToken);
        if (existing is not null)
        {
            return Result.Success();
        }

        await _userRoleRepository.AddAsync(UserRole.Create(command.UserId, role.Id), cancellationToken);

        // Audit the real change (not the idempotent already-held path). Committed atomically with the assignment
        // by the command's transaction.
        _auditRepository.Add(UserRoleAuditEntry.Record(
            command.UserId, role.Id, role.Key, UserRoleAuditEntry.Assigned, _currentUser.LocalUserId, _timeProvider.GetUtcNow()));

        return Result.Success();
    }
}
