using Talim.Erp.SharedKernel.Behaviors;
using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Authorization.Commands.RevokeUserRole;

public sealed record RevokeUserRoleCommand(Guid UserId, Guid RoleId)
    : IRequest<Result>, ITransactional;
