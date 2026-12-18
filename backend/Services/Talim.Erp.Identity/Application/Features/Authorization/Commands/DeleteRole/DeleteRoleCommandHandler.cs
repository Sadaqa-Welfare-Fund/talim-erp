using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Infrastructure.Options;
using Talim.Erp.SharedKernel.Behaviors;
using Ardalis.Result;
using Mediator;
using Microsoft.Extensions.Options;

namespace Talim.Erp.Identity.Application.Features.Authorization.Commands.DeleteRole;

public sealed class DeleteRoleCommandHandler(
    IRoleRepository roleRepository,
    IUserRoleRepository userRoleRepository,
    IAuthzMapVersionRepository versionRepository,
    IAuthzCacheInvalidator cacheInvalidator,
    IPostCommitActions postCommitActions,
    IOptions<AuthorizationOptions> authzOptions)
    : IRequestHandler<DeleteRoleCommand, Result>
{
    private readonly IRoleRepository _roleRepository = roleRepository;
    private readonly IUserRoleRepository _userRoleRepository = userRoleRepository;
    private readonly IAuthzMapVersionRepository _versionRepository = versionRepository;
    private readonly IAuthzCacheInvalidator _cacheInvalidator = cacheInvalidator;
    private readonly IPostCommitActions _postCommitActions = postCommitActions;
    private readonly AuthorizationOptions _authz = authzOptions.Value;

    public async ValueTask<Result> Handle(DeleteRoleCommand command, CancellationToken cancellationToken)
    {
        var role = await _roleRepository.GetByKeyAsync(command.Key, cancellationToken);
        if (role is null)
        {
            return Result.NotFound($"Role '{command.Key}' not found.");
        }

        // Guard 1: never delete the bootstrap admin role — that would strip the seed admin and risk lock-out.
        if (!string.IsNullOrWhiteSpace(_authz.BootstrapAdminRole)
            && string.Equals(role.Key, _authz.BootstrapAdminRole.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return Result.Forbidden();
        }

        // Guard 2: block if the role is assigned to anyone. The UserRole FK cascades, so a raw delete would remove
        // assignments WITHOUT an audit entry (bypassing RevokeUserRole). Force revoke-first so the audit stays whole.
        if (await _userRoleRepository.AnyByRoleIdAsync(role.Id, cancellationToken))
        {
            return Result.Conflict($"Role '{role.Key}' is assigned to one or more users; revoke it before deleting.");
        }

        // Unused role: delete it. RolePermission mappings clear via the FK cascade, so the map changes → bump + evict.
        await _roleRepository.DeleteAsync(role, cancellationToken);
        (await _versionRepository.GetTrackedAsync(cancellationToken)).Bump();
        _postCommitActions.Enqueue(ct => _cacheInvalidator.InvalidateAsync(ct));
        return Result.Success();
    }
}
