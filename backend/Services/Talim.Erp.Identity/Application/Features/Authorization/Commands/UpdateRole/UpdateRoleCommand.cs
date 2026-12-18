using Talim.Erp.SharedKernel.Behaviors;
using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Authorization.Commands.UpdateRole;

public sealed record UpdateRoleCommand(string Key, string? Description) : IRequest<Result>, ITransactional;
