using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.Tags.Mappers;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Tags.Queries.GetTag;

public sealed class GetTagQueryHandler(ITagRepository repository)
    : IRequestHandler<GetTagQuery, Result<TagDto>>
{
    private readonly ITagRepository _repository = repository;

    public async ValueTask<Result<TagDto>> Handle(GetTagQuery request, CancellationToken cancellationToken)
    {
        var tag = await _repository.GetByIdAsync(request.Id, cancellationToken);

        return tag is null
            ? Result<TagDto>.NotFound()
            : Result<TagDto>.Success(TagMappers.ToDto(tag));
    }
}
