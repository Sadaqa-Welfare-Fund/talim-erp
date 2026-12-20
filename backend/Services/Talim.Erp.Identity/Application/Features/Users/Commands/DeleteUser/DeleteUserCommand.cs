using Talim.Erp.SharedKernel.Behaviors;
using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Users.Commands.DeleteUser;

/// <summary>
/// Deletes the local user <paramref name="UserId"/>: Keycloak account deleted, local row soft-deleted (history keeps
/// the name), every role revoked. Final — there is no undelete.
/// </summary>
public sealed record DeleteUserCommand(Guid UserId) : IRequest<Result>, ITransactional;
