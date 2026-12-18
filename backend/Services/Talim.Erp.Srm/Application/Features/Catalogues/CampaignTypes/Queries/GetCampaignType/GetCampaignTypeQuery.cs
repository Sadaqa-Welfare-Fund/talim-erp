using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.CampaignTypes.Queries.GetCampaignType;

public sealed record GetCampaignTypeQuery(Guid Id) : IRequest<Result<CampaignTypeDto>>;
