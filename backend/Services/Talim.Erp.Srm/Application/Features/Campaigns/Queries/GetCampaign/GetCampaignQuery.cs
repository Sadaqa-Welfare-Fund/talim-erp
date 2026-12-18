using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Campaigns.Queries.GetCampaign;

public sealed record GetCampaignQuery(Guid Id) : IRequest<Result<CampaignDto>>;
