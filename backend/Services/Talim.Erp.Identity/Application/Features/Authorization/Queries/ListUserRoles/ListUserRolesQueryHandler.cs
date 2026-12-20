using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Application.Features.Authorization;
using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Authorization.Queries.ListUserRoles;

public sealed class ListUserRolesQueryHandler(
    IUserRoleRepository userRoleRepository,
    IRoleRepository roleRepository)
    : IRequestHandler<ListUserRolesQuery, Result<IReadOnlyList<RoleDto>>>
{
    private readonly IUserRoleRepository _userRoleRepository = userRoleRepository;
    private readonly IRoleRepository _roleRepository = roleRepository;

    public async ValueTask<Result<IReadOnlyList<RoleDto>>> Handle(
        ListUserRolesQuery request, CancellationToken cancellationToken)
    {
        var assignments = await _userRoleRepository.ListByUserIdAsync(request.UserId, cancellationToken);
        if (assignments.Count == 0)
        {
            return Result<IReadOnlyList<RoleDto>>.Success([]);
        }

        var assignedRoleIds = assignments.Select(a => a.RoleId).ToHashSet();
        var roles = await _roleRepository.ListAsync(cancellationToken);

        IReadOnlyList<RoleDto> dtos = roles
            .Where(r => assignedRoleIds.Contains(r.Id))
            .OrderBy(r => r.Key, StringComparer.Ordinal)
            .Select(r => new RoleDto(r.Id, r.Key, r.Description))
            .ToList();

        return Result<IReadOnlyList<RoleDto>>.Success(dtos);
    }
}
