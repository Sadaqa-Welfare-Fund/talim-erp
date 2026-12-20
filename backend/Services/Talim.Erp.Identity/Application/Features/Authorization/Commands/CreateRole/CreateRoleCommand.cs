using Talim.Erp.Identity.Application.Features.Authorization;
using Talim.Erp.SharedKernel.Behaviors;
using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Authorization.Commands.CreateRole;

public sealed record CreateRoleCommand(string Key, string? Description)
    : IRequest<Result<RoleDto>>, ITransactional;
