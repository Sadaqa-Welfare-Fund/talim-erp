using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Application.Features.Authorization;
using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Authorization.Commands.CreateRole;

public sealed class CreateRoleCommandHandler(IRoleRepository roleRepository)
    : IRequestHandler<CreateRoleCommand, Result<RoleDto>>
{
    private readonly IRoleRepository _roleRepository = roleRepository;

    public async ValueTask<Result<RoleDto>> Handle(CreateRoleCommand command, CancellationToken cancellationToken)
    {
        // Role.Create normalizes the key (trim + lowercase); check by key so the conflict is detected against
        // the same normalized form the unique index enforces.
        var existing = await _roleRepository.GetByKeyAsync(command.Key, cancellationToken);
        if (existing is not null)
        {
            return Result<RoleDto>.Conflict($"Role '{command.Key.Trim().ToLowerInvariant()}' already exists.");
        }

        var role = Role.Create(command.Key, command.Description);
        await _roleRepository.AddAsync(role, cancellationToken);

        // No authz map version bump / cache eviction: a new role has no permissions yet, so the role→permission
        // map is unchanged. Permissions are attached later via SetRolePermissions (which does bump the version).
        return Result<RoleDto>.Success(new RoleDto(role.Id, role.Key, role.Description));
    }
}
