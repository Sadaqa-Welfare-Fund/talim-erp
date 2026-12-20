using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.Tags.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Tags.Commands.UpdateTag;

/// <summary>Loads the tag, full-replaces its editable fields and persists. NotFound on unknown id, Invalid on
/// a name collision with a different tag.</summary>
public sealed class UpdateTagCommandHandler(ITagRepository repository)
    : IRequestHandler<UpdateTagCommand, Result<TagDto>>
{
    private readonly ITagRepository _repository = repository;

    public async ValueTask<Result<TagDto>> Handle(UpdateTagCommand request, CancellationToken cancellationToken)
    {
        var tag = await _repository.GetByIdAsync(request.Id, cancellationToken);
        if (tag is null)
        {
            return Result<TagDto>.NotFound();
        }

        var existing = await _repository.FirstOrDefaultAsync(
            new TagByNameSpecification(request.Name), cancellationToken);
        if (existing is not null && existing.Id != tag.Id)
        {
            return Result<TagDto>.Invalid(new ValidationError
            {
                Identifier = nameof(request.Name),
                ErrorMessage = $"A tag named '{request.Name.Trim()}' already exists.",
            });
        }

        tag.Update(request.Name, request.IsActive);
        await _repository.UpdateAsync(tag, cancellationToken);

        return Result<TagDto>.Success(TagMappers.ToDto(tag));
    }
}
