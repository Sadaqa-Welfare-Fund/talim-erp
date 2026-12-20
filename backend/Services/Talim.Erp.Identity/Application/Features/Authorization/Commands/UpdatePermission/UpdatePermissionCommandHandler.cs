using Talim.Erp.Identity.Application.Contracts.Persistence;
using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Authorization.Commands.UpdatePermission;

public sealed class UpdatePermissionCommandHandler(IPermissionRepository permissionRepository)
    : IRequestHandler<UpdatePermissionCommand, Result>
{
    private readonly IPermissionRepository _permissionRepository = permissionRepository;

    public async ValueTask<Result> Handle(UpdatePermissionCommand command, CancellationToken cancellationToken)
    {
        var permission = await _permissionRepository.GetByIdAsync<Guid>(command.Id, cancellationToken);
        if (permission is null)
        {
            return Result.NotFound();
        }

        // System permission descriptions are owned by the code manifest/reconciler (re-applied on boot), so an edit
        // would be overwritten — deny it, consistent with DeletePermission's IsSystem guard (ADR-0008).
        if (permission.IsSystem)
        {
            return Result.Forbidden();
        }

        // Description-only; the key is immutable. Cosmetic → no authz map version bump.
        permission.Update(command.Description);
        return Result.Success();
    }
}
