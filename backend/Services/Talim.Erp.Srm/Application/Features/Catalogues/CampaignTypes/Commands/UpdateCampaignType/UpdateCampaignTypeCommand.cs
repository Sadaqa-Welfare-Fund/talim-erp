using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.CampaignTypes.Commands.UpdateCampaignType;

public sealed record UpdateCampaignTypeCommand(Guid Id, string Name, string Code, bool IsActive)
    : IRequest<Result<CampaignTypeDto>>, ITransactional;
