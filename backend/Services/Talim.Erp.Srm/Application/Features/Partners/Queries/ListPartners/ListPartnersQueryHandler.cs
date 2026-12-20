using Ardalis.Result;
using Ardalis.SmartEnum;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Domain.Partners.Specifications;

namespace Talim.Erp.Srm.Application.Features.Partners.Queries.ListPartners;

public sealed class ListPartnersQueryHandler(
    IPartnerRepository repository,
    IPartnerCatalogueNameResolver names,
    IContactRepository contacts)
    : IRequestHandler<ListPartnersQuery, Result<PaginationResult<PartnerListItemDto>>>
{
    private readonly IPartnerRepository _repository = repository;
    private readonly IPartnerCatalogueNameResolver _names = names;
    private readonly IContactRepository _contacts = contacts;

    public async ValueTask<Result<PaginationResult<PartnerListItemDto>>> Handle(
        ListPartnersQuery request, CancellationToken cancellationToken)
    {
        PartnerStatus? statusFilter = null;
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            if (!SmartEnum<PartnerStatus>.TryFromName(request.Status, ignoreCase: true, out statusFilter))
            {
                return Result<PaginationResult<PartnerListItemDto>>.Invalid(
                    new ValidationError { Identifier = nameof(request.Status), ErrorMessage = $"'{request.Status}' is not a valid PartnerStatus." });
            }
        }

        RiskLevel? riskLevelFilter = null;
        if (!string.IsNullOrWhiteSpace(request.RiskLevel))
        {
            if (!SmartEnum<RiskLevel>.TryFromName(request.RiskLevel, ignoreCase: true, out riskLevelFilter))
            {
                return Result<PaginationResult<PartnerListItemDto>>.Invalid(
                    new ValidationError { Identifier = nameof(request.RiskLevel), ErrorMessage = $"'{request.RiskLevel}' is not a valid RiskLevel." });
            }
        }

        // Languages are not held by the partner, so this one filter is resolved before the specification sees
        // it: the contacts side answers which partners qualify, and the spec narrows by those ids. Null when no
        // language filter was supplied — an EMPTY list means one was and nothing matched, which must return an
        // empty page rather than every partner.
        //
        // The empty ids are dropped HERE rather than left to the spec's NonEmpty, which this filter never
        // reaches: a filter carrying only Guid.Empty is an absent filter (`partner-list-filters`), and asking
        // the contacts side about it would come back with nothing matched — the one reading that turns "no
        // filter" into an empty page.
        var requestedLanguageIds = request.LanguageIds?.Where(id => id != Guid.Empty).ToList() ?? [];
        var languageMatchedPartnerIds = requestedLanguageIds.Count > 0
            ? await _contacts.ListPartnerIdsSpeakingAllAsync(requestedLanguageIds, cancellationToken)
            : null;

        // Catalogue ids are not resolved against their catalogues: an unknown id is a filter that matches
        // nothing, not a bad request. Empty ids are dropped by the spec.
        var spec = new PartnersListSpecification(
            request.Search,
            statusFilter,
            riskLevelFilter,
            request.MouSigned,
            request.ApprovedForNewProjects,
            request.CountryIds,
            languageMatchedPartnerIds,
            request.ServedProgramAreaIds,
            request.JudgedProgramAreaIds,
            request.RedFlagIds,
            request.PartnerTypeIds,
            request.PageNumber,
            request.PageSize,
            request.SortBy,
            request.SortDirection,
            request.TagIds);
        var partners = await _repository.ListAsync(spec, cancellationToken);

        // Same spec for the total: Ardalis CountAsync evaluates criteria-only (applies the Where filter,
        // ignores OrderBy/Skip/Take), so the count reflects the filter, not the page window.
        var totalCount = await _repository.CountAsync(spec, cancellationToken);

        // One lookup for the page — the partner types in use. The list references no other catalogue and joins
        // no link table; resolving more would be work whose result the list item discards.
        var catalogueNames = await _names.ResolveForListAsync(partners, cancellationToken);

        IReadOnlyCollection<PartnerListItemDto> items = partners
            .Select(p => PartnerMappers.ToListItemDto(p, catalogueNames))
            .ToList();

        return Result<PaginationResult<PartnerListItemDto>>.Success(
            new PaginationResult<PartnerListItemDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
