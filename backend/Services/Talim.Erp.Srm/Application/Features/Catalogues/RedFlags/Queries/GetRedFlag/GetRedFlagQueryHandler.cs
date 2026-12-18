using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.RedFlags.Mappers;

namespace Talim.Erp.Srm.Application.Features.Catalogues.RedFlags.Queries.GetRedFlag;

public sealed class GetRedFlagQueryHandler(IRedFlagRepository repository)
    : IRequestHandler<GetRedFlagQuery, Result<RedFlagDto>>
{
    private readonly IRedFlagRepository _repository = repository;

    public async ValueTask<Result<RedFlagDto>> Handle(GetRedFlagQuery request, CancellationToken cancellationToken)
    {
        var redFlag = await _repository.GetByIdAsync(request.Id, cancellationToken);

        return redFlag is null
            ? Result<RedFlagDto>.NotFound()
            : Result<RedFlagDto>.Success(RedFlagMappers.ToDto(redFlag));
    }
}
