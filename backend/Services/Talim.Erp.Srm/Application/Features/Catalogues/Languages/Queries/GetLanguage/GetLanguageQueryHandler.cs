using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.Languages.Mappers;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Languages.Queries.GetLanguage;

public sealed class GetLanguageQueryHandler(ILanguageRepository repository)
    : IRequestHandler<GetLanguageQuery, Result<LanguageDto>>
{
    private readonly ILanguageRepository _repository = repository;

    public async ValueTask<Result<LanguageDto>> Handle(GetLanguageQuery request, CancellationToken cancellationToken)
    {
        var language = await _repository.GetByIdAsync(request.Id, cancellationToken);

        return language is null
            ? Result<LanguageDto>.NotFound()
            : Result<LanguageDto>.Success(LanguageMappers.ToDto(language));
    }
}
