using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.Tags.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Tags.Queries.ListTags;

public sealed class ListTagsQueryHandler(ITagRepository repository)
    : IRequestHandler<ListTagsQuery, Result<IReadOnlyCollection<TagDto>>>
{
    private readonly ITagRepository _repository = repository;

    public async ValueTask<Result<IReadOnlyCollection<TagDto>>> Handle(
        ListTagsQuery request, CancellationToken cancellationToken)
    {
        var tags = await _repository.ListAsync(
            new TagsListSpecification(request.ActiveOnly), cancellationToken);

        IReadOnlyCollection<TagDto> items = tags.Select(TagMappers.ToDto).ToList();

        return Result<IReadOnlyCollection<TagDto>>.Success(items);
    }
}
