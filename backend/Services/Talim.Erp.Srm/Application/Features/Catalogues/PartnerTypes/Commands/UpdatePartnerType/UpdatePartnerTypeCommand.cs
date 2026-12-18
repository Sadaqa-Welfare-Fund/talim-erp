using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.PartnerTypes.Commands.UpdatePartnerType;

public sealed record UpdatePartnerTypeCommand(Guid Id, string Name, bool IsActive)
    : IRequest<Result<PartnerTypeDto>>, ITransactional;
