using Talim.Erp.SharedKernel.Behaviors;
using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Authorization.Commands.SetRolePermissions;

public sealed record SetRolePermissionsCommand(string RoleKey, IReadOnlyList<string> PermissionKeys)
    : IRequest<Result>, ITransactional;
