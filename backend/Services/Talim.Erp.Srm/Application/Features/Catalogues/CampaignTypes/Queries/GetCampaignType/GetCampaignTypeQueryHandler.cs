using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.CampaignTypes.Mappers;

namespace Talim.Erp.Srm.Application.Features.Catalogues.CampaignTypes.Queries.GetCampaignType;

public sealed class GetCampaignTypeQueryHandler(ICampaignTypeRepository repository)
    : IRequestHandler<GetCampaignTypeQuery, Result<CampaignTypeDto>>
{
    private readonly ICampaignTypeRepository _repository = repository;

    public async ValueTask<Result<CampaignTypeDto>> Handle(GetCampaignTypeQuery request, CancellationToken cancellationToken)
    {
        var campaignType = await _repository.GetByIdAsync(request.Id, cancellationToken);

        return campaignType is null
            ? Result<CampaignTypeDto>.NotFound()
            : Result<CampaignTypeDto>.Success(CampaignTypeMappers.ToDto(campaignType));
    }
}
