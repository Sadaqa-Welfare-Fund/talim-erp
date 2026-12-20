using Talim.Erp.SharedKernel.Behaviors;
using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Users.Commands.DeactivateUser;

/// <summary>Deactivates the local user <paramref name="UserId"/>: disabled in Keycloak, sessions ended, every role revoked.</summary>
public sealed record DeactivateUserCommand(Guid UserId) : IRequest<Result>, ITransactional;
