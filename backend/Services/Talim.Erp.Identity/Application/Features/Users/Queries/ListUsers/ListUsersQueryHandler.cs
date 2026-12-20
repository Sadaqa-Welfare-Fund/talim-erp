using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Application.DTOs;
using Talim.Erp.Identity.Application.Mappers;
using Talim.Erp.SharedKernel.Repositories;
using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Users.Queries.ListUsers;

public sealed class ListUsersQueryHandler(
    IUserRepository userRepository,
    IUserRoleRepository userRoleRepository,
    IRoleRepository roleRepository)
    : IRequestHandler<ListUsersQuery, Result<PaginationResult<UserDto>>>
{
    private readonly IUserRepository _userRepository = userRepository;
    private readonly IUserRoleRepository _userRoleRepository = userRoleRepository;
    private readonly IRoleRepository _roleRepository = roleRepository;

    public async ValueTask<Result<PaginationResult<UserDto>>> Handle(ListUsersQuery request, CancellationToken cancellationToken)
    {
        Guid? roleId = null;
        if (!string.IsNullOrWhiteSpace(request.RoleKey))
        {
            var role = await _roleRepository.GetByKeyAsync(request.RoleKey, cancellationToken);
            if (role is null)
            {
                // Unknown role → empty page (not an error).
                return Result<PaginationResult<UserDto>>.Success(
                    new PaginationResult<UserDto>([], 0, request.Page, request.PageSize));
            }
            roleId = role.Id;
        }

        var (users, totalCount) = await _userRepository.ListPagedAsync(
            request.Page, request.PageSize, request.Search, roleId, request.IncludeInactive, cancellationToken);

        // Batch role keys for the whole page in one query (no N+1), then attach per user.
        var rolesByUser = await _userRoleRepository.ListRoleKeysByUserIdsAsync(users.Select(u => u.Id), cancellationToken);

        IReadOnlyCollection<UserDto> dtos = users
            .Select(u => UserMapper.ToDto(u) with
            {
                Roles = rolesByUser.TryGetValue(u.Id, out var keys) ? keys : []
            })
            .ToList();

        return Result<PaginationResult<UserDto>>.Success(
            new PaginationResult<UserDto>(dtos, totalCount, request.Page, request.PageSize));
    }
}
