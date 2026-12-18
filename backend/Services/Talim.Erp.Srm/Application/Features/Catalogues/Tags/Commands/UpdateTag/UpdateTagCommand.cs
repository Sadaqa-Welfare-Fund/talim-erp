using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Tags.Commands.UpdateTag;

public sealed record UpdateTagCommand(Guid Id, string Name, bool IsActive)
    : IRequest<Result<TagDto>>, ITransactional;
