using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.Languages.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Languages.Queries.ListLanguages;

public sealed class ListLanguagesQueryHandler(ILanguageRepository repository)
    : IRequestHandler<ListLanguagesQuery, Result<IReadOnlyCollection<LanguageDto>>>
{
    private readonly ILanguageRepository _repository = repository;

    public async ValueTask<Result<IReadOnlyCollection<LanguageDto>>> Handle(
        ListLanguagesQuery request, CancellationToken cancellationToken)
    {
        var languages = await _repository.ListAsync(
            new LanguagesListSpecification(request.ActiveOnly), cancellationToken);

        IReadOnlyCollection<LanguageDto> items = languages.Select(LanguageMappers.ToDto).ToList();

        return Result<IReadOnlyCollection<LanguageDto>>.Success(items);
    }
}
