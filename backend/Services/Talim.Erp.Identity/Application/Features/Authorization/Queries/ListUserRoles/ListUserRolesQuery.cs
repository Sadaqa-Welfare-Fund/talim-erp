using Talim.Erp.Identity.Application.Features.Authorization;
using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Authorization.Queries.ListUserRoles;

public sealed record ListUserRolesQuery(Guid UserId) : IRequest<Result<IReadOnlyList<RoleDto>>>;
