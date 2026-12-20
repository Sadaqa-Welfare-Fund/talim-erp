using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Authorization.Queries.ListPermissions;

public sealed record ListPermissionsQuery : IRequest<Result<IReadOnlyList<PermissionDto>>>;
