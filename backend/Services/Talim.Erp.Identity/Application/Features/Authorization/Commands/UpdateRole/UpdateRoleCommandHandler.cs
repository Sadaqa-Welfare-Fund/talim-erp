using Talim.Erp.Identity.Application.Contracts.Persistence;
using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Authorization.Commands.UpdateRole;

public sealed class UpdateRoleCommandHandler(IRoleRepository roleRepository)
    : IRequestHandler<UpdateRoleCommand, Result>
{
    private readonly IRoleRepository _roleRepository = roleRepository;

    public async ValueTask<Result> Handle(UpdateRoleCommand command, CancellationToken cancellationToken)
    {
        var role = await _roleRepository.GetByKeyAsync(command.Key, cancellationToken);
        if (role is null)
        {
            return Result.NotFound($"Role '{command.Key}' not found.");
        }

        // Description-only; the key is immutable. Cosmetic → no authz map version bump.
        role.Update(command.Description);
        return Result.Success();
    }
}
