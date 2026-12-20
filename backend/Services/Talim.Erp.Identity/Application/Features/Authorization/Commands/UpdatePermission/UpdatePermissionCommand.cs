using Talim.Erp.SharedKernel.Behaviors;
using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Authorization.Commands.UpdatePermission;

public sealed record UpdatePermissionCommand(Guid Id, string? Description) : IRequest<Result>, ITransactional;
