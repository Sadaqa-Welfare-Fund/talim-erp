using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Application.DTOs;
using Talim.Erp.Identity.Application.Mappers;
using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Users.Queries.GetUser;

public sealed class GetUserQueryHandler(IUserRepository userRepository, IUserRoleRepository userRoleRepository)
    : IRequestHandler<GetUserQuery, Result<UserDto>>
{
    private readonly IUserRepository _userRepository = userRepository;
    private readonly IUserRoleRepository _userRoleRepository = userRoleRepository;

    public async ValueTask<Result<UserDto>> Handle(GetUserQuery request, CancellationToken cancellationToken)
    {
        var user = await _userRepository.GetByExternalIdIncludingDeletedAsync(request.ExternalId, cancellationToken);

        if (user is null || (user.IsDeleted && !request.IncludeDeleted))
        {
            return Result<UserDto>.NotFound($"User with external ID '{request.ExternalId}' not found.");
        }

        var roles = await _userRoleRepository.ListRoleKeysByUserIdAsync(user.Id, cancellationToken);
        return Result<UserDto>.Success(UserMapper.ToDto(user) with { Roles = roles });
    }
}
