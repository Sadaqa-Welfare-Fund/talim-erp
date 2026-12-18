using Talim.Erp.SharedKernel.Behaviors;
using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Users.Commands.ReactivateUser;

/// <summary>Reactivates the local user <paramref name="UserId"/>: enabled in Keycloak; no role is restored.</summary>
public sealed record ReactivateUserCommand(Guid UserId) : IRequest<Result>, ITransactional;
