using Ardalis.Result;
using Ardalis.SmartEnum;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Campaigns.Mappers;
using Talim.Erp.Srm.Domain.Campaigns.Enums;
using Talim.Erp.Srm.Domain.Campaigns.Specifications;

namespace Talim.Erp.Srm.Application.Features.Campaigns.Queries.ListCampaigns;

public sealed class ListCampaignsQueryHandler(
    ICampaignRepository repository, ICampaignCatalogueNameResolver names)
    : IRequestHandler<ListCampaignsQuery, Result<PaginationResult<CampaignListItemDto>>>
{
    private readonly ICampaignRepository _repository = repository;
    private readonly ICampaignCatalogueNameResolver _names = names;

    public async ValueTask<Result<PaginationResult<CampaignListItemDto>>> Handle(
        ListCampaignsQuery request, CancellationToken cancellationToken)
    {
        // Status is parsed here, not in the validator: an unknown value is a bad request naming this field.
        CampaignStatus? statusFilter = null;
        if (!string.IsNullOrWhiteSpace(request.Status)
            && !SmartEnum<CampaignStatus>.TryFromName(request.Status, ignoreCase: true, out statusFilter))
        {
            return Invalid(nameof(request.Status), $"'{request.Status}' is not a valid CampaignStatus.");
        }

        // Catalogue ids are not resolved against their catalogue: an unknown type id is a filter that matches
        // nothing, not a bad request. Empty ids are dropped by the spec.
        var spec = new CampaignsListSpecification(
            request.Search,
            statusFilter,
            request.CampaignTypeIds,
            request.From,
            request.To,
            request.IncludeArchived,
            request.PageNumber,
            request.PageSize,
            request.TagIds);

        var campaigns = await _repository.ListAsync(spec, cancellationToken);

        // Same spec for the total: Ardalis CountAsync evaluates criteria-only, so the count reflects the
        // filter, not the page window.
        var totalCount = await _repository.CountAsync(spec, cancellationToken);

        // One lookup for the whole page — the campaign types in use.
        var catalogueNames = await _names.ResolveForListAsync(campaigns, cancellationToken);

        IReadOnlyCollection<CampaignListItemDto> items = campaigns
            .Select(c => CampaignMappers.ToListItemDto(c, catalogueNames))
            .ToList();

        return Result<PaginationResult<CampaignListItemDto>>.Success(
            new PaginationResult<CampaignListItemDto>(items, totalCount, request.PageNumber, request.PageSize));
    }

    private static Result<PaginationResult<CampaignListItemDto>> Invalid(string identifier, string message) =>
        Result<PaginationResult<CampaignListItemDto>>.Invalid(
            new ValidationError { Identifier = identifier, ErrorMessage = message });
}
