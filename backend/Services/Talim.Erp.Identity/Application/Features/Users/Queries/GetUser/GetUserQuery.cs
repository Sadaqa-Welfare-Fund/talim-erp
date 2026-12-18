using Talim.Erp.Identity.Application.DTOs;
using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Users.Queries.GetUser;

/// <summary>Reads a user by Keycloak id. A soft-deleted user is NotFound unless <paramref name="IncludeDeleted"/> —
/// only <c>/me</c> sets it, so a deleted caller still holding a token learns they are inactive.</summary>
public sealed record GetUserQuery(string ExternalId, bool IncludeDeleted = false) : IRequest<Result<UserDto>>;
