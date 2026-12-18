using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Application.Contracts.Services;
using Talim.Erp.Identity.Domain.Aggregates.Authorization;

namespace Talim.Erp.Identity.Infrastructure.Services;

/// <inheritdoc />
public sealed class UserRoleRevoker(
    IUserRoleRepository userRoleRepository,
    IRoleRepository roleRepository,
    IUserRoleAuditRepository auditRepository) : IUserRoleRevoker
{
    private readonly IUserRoleRepository _userRoleRepository = userRoleRepository;
    private readonly IRoleRepository _roleRepository = roleRepository;
    private readonly IUserRoleAuditRepository _auditRepository = auditRepository;

    public async Task RevokeAllAsync(Guid userId, Guid? actorUserId, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        var assignments = await _userRoleRepository.ListByUserIdAsync(userId, cancellationToken);
        foreach (var assignment in assignments)
        {
            await _userRoleRepository.DeleteAsync(assignment, cancellationToken);

            var role = await _roleRepository.GetByIdAsync(assignment.RoleId, cancellationToken);
            _auditRepository.Add(UserRoleAuditEntry.Record(
                userId, assignment.RoleId, role?.Key ?? string.Empty, UserRoleAuditEntry.Revoked, actorUserId, nowUtc));
        }
    }
}
