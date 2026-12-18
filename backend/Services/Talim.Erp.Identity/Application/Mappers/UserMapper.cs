using Talim.Erp.ApiContracts.Identity.Responses;
using Talim.Erp.Identity.Application.DTOs;
using Talim.Erp.Identity.Domain.Aggregates.User;

namespace Talim.Erp.Identity.Application.Mappers;

public static class UserMapper
{
    // Roles are not on the User aggregate — the handler injects them (via `with { Roles = … }`); default empty.
    public static UserDto ToDto(User user) => new(
        user.Id,
        user.ExternalId.Value,
        user.Username,
        user.Email,
        user.FirstName,
        user.LastName,
        user.DisplayName,
        user.IsActive,
        user.LastSyncedUtc,
        Roles: []);

    public static UserResponse ToResponse(UserDto dto) => new(
        dto.Id,
        dto.ExternalId,
        dto.Username,
        dto.Email,
        dto.FirstName,
        dto.LastName,
        dto.DisplayName,
        dto.IsActive,
        dto.LastSyncedUtc,
        dto.Roles);
}
