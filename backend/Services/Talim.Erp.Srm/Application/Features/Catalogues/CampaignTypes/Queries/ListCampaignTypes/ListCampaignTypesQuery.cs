using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.CampaignTypes.Queries.ListCampaignTypes;

public sealed record ListCampaignTypesQuery(bool? ActiveOnly = null)
    : IRequest<Result<IReadOnlyCollection<CampaignTypeDto>>>;
