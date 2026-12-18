using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.PartnerTypes.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.PartnerTypes.Queries.ListPartnerTypes;

public sealed class ListPartnerTypesQueryHandler(IPartnerTypeRepository repository)
    : IRequestHandler<ListPartnerTypesQuery, Result<IReadOnlyCollection<PartnerTypeDto>>>
{
    private readonly IPartnerTypeRepository _repository = repository;

    public async ValueTask<Result<IReadOnlyCollection<PartnerTypeDto>>> Handle(
        ListPartnerTypesQuery request, CancellationToken cancellationToken)
    {
        var partnerTypes = await _repository.ListAsync(
            new PartnerTypesListSpecification(request.ActiveOnly), cancellationToken);

        IReadOnlyCollection<PartnerTypeDto> items = partnerTypes.Select(PartnerTypeMappers.ToDto).ToList();

        return Result<IReadOnlyCollection<PartnerTypeDto>>.Success(items);
    }
}
