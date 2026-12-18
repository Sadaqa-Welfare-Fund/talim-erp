using Talim.Erp.Identity.Application.DTOs;
using Talim.Erp.SharedKernel.Repositories;
using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Users.Queries.ListUsers;

public sealed record ListUsersQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? RoleKey = null,
    bool IncludeInactive = false) : IRequest<Result<PaginationResult<UserDto>>>;
