using Talim.Erp.SharedKernel.Behaviors;
using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Authorization.Commands.DeletePermission;

public sealed record DeletePermissionCommand(Guid Id)
    : IRequest<Result>, ITransactional;
