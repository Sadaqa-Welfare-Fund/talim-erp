using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Campaigns.Mappers;

namespace Talim.Erp.Srm.Application.Features.Campaigns.Queries.GetCampaign;

public sealed class GetCampaignQueryHandler(
    ICampaignRepository repository, ICampaignCatalogueNameResolver names)
    : IRequestHandler<GetCampaignQuery, Result<CampaignDto>>
{
    private readonly ICampaignRepository _repository = repository;
    private readonly ICampaignCatalogueNameResolver _names = names;

    public async ValueTask<Result<CampaignDto>> Handle(GetCampaignQuery request, CancellationToken cancellationToken)
    {
        // GetWithTagsAsync, not GetByIdAsync: the root alone would answer with no tags.
        var campaign = await _repository.GetWithTagsAsync(request.Id, cancellationToken);
        if (campaign is null)
        {
            return Result<CampaignDto>.NotFound();
        }

        var catalogueNames = await _names.ResolveAsync(campaign, cancellationToken);
        return Result<CampaignDto>.Success(CampaignMappers.ToDto(campaign, catalogueNames));
    }
}
