using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.CampaignTypes.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.CampaignTypes.Queries.ListCampaignTypes;

public sealed class ListCampaignTypesQueryHandler(ICampaignTypeRepository repository)
    : IRequestHandler<ListCampaignTypesQuery, Result<IReadOnlyCollection<CampaignTypeDto>>>
{
    private readonly ICampaignTypeRepository _repository = repository;

    public async ValueTask<Result<IReadOnlyCollection<CampaignTypeDto>>> Handle(
        ListCampaignTypesQuery request, CancellationToken cancellationToken)
    {
        var campaignTypes = await _repository.ListAsync(
            new CampaignTypesListSpecification(request.ActiveOnly), cancellationToken);

        IReadOnlyCollection<CampaignTypeDto> items = campaignTypes.Select(CampaignTypeMappers.ToDto).ToList();

        return Result<IReadOnlyCollection<CampaignTypeDto>>.Success(items);
    }
}
