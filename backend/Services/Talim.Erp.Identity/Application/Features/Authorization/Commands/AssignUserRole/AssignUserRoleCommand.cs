using Talim.Erp.SharedKernel.Behaviors;
using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Authorization.Commands.AssignUserRole;

/// <summary>Assigns the role identified by <paramref name="RoleKey"/> to the local user <paramref name="UserId"/>.</summary>
public sealed record AssignUserRoleCommand(Guid UserId, string RoleKey)
    : IRequest<Result>, ITransactional;
