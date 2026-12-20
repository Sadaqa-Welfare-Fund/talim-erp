using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Users.Commands.TriggerUserSync;

/// <summary>Requests an immediate, out-of-band run of the Keycloak user mirror job.</summary>
public sealed record TriggerUserSyncCommand : IRequest<Result>;
