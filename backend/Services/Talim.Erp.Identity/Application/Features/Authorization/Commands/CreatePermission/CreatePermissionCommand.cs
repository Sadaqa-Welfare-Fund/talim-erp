using Talim.Erp.SharedKernel.Behaviors;
using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Identity.Application.Features.Authorization.Commands.CreatePermission;

public sealed record CreatePermissionCommand(string Key, string Description)
    : IRequest<Result>, ITransactional;
