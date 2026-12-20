using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.RedFlags.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.RedFlags.Queries.ListRedFlags;

public sealed class ListRedFlagsQueryHandler(IRedFlagRepository repository)
    : IRequestHandler<ListRedFlagsQuery, Result<IReadOnlyCollection<RedFlagDto>>>
{
    private readonly IRedFlagRepository _repository = repository;

    public async ValueTask<Result<IReadOnlyCollection<RedFlagDto>>> Handle(
        ListRedFlagsQuery request, CancellationToken cancellationToken)
    {
        var redFlags = await _repository.ListAsync(
            new RedFlagsListSpecification(request.ActiveOnly), cancellationToken);

        IReadOnlyCollection<RedFlagDto> items = redFlags.Select(RedFlagMappers.ToDto).ToList();

        return Result<IReadOnlyCollection<RedFlagDto>>.Success(items);
    }
}
