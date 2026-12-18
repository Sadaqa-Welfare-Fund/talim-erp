using Talim.Erp.SharedKernel.Behaviors;
using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Authorization.Commands.DeleteRole;

public sealed record DeleteRoleCommand(string Key) : IRequest<Result>, ITransactional;
