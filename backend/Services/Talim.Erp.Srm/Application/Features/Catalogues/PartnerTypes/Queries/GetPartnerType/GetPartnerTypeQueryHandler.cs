using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.PartnerTypes.Mappers;

namespace Talim.Erp.Srm.Application.Features.Catalogues.PartnerTypes.Queries.GetPartnerType;

public sealed class GetPartnerTypeQueryHandler(IPartnerTypeRepository repository)
    : IRequestHandler<GetPartnerTypeQuery, Result<PartnerTypeDto>>
{
    private readonly IPartnerTypeRepository _repository = repository;

    public async ValueTask<Result<PartnerTypeDto>> Handle(GetPartnerTypeQuery request, CancellationToken cancellationToken)
    {
        var partnerType = await _repository.GetByIdAsync(request.Id, cancellationToken);

        return partnerType is null
            ? Result<PartnerTypeDto>.NotFound()
            : Result<PartnerTypeDto>.Success(PartnerTypeMappers.ToDto(partnerType));
    }
}
