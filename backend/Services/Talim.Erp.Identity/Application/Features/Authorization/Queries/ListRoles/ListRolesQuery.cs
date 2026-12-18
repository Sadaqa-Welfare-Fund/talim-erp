using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Authorization.Queries.ListRoles;

public sealed record ListRolesQuery : IRequest<Result<IReadOnlyList<RoleDto>>>;
