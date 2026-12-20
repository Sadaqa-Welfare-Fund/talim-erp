using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.RedFlags.Commands.UpdateRedFlag;

public sealed record UpdateRedFlagCommand(Guid Id, string Name, bool IsActive)
    : IRequest<Result<RedFlagDto>>, ITransactional;
