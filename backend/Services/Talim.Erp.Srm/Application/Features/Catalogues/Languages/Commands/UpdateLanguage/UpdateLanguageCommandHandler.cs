using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.Languages.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Languages.Commands.UpdateLanguage;

/// <summary>Loads the language, full-replaces its editable fields and persists. NotFound on unknown id,
/// Invalid on a name collision with a different language.</summary>
public sealed class UpdateLanguageCommandHandler(ILanguageRepository repository)
    : IRequestHandler<UpdateLanguageCommand, Result<LanguageDto>>
{
    private readonly ILanguageRepository _repository = repository;

    public async ValueTask<Result<LanguageDto>> Handle(UpdateLanguageCommand request, CancellationToken cancellationToken)
    {
        var language = await _repository.GetByIdAsync(request.Id, cancellationToken);
        if (language is null)
        {
            return Result<LanguageDto>.NotFound();
        }

        var existing = await _repository.FirstOrDefaultAsync(
            new LanguageByNameSpecification(request.Name), cancellationToken);
        if (existing is not null && existing.Id != language.Id)
        {
            return Result<LanguageDto>.Invalid(new ValidationError
            {
                Identifier = nameof(request.Name),
                ErrorMessage = $"A language named '{request.Name.Trim()}' already exists.",
            });
        }

        language.Update(request.Name, request.IsActive);
        await _repository.UpdateAsync(language, cancellationToken);

        return Result<LanguageDto>.Success(LanguageMappers.ToDto(language));
    }
}
