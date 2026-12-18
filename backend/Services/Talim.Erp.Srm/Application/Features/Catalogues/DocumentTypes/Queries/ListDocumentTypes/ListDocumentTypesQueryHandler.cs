using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.DocumentTypes.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.DocumentTypes.Queries.ListDocumentTypes;

public sealed class ListDocumentTypesQueryHandler(IDocumentTypeRepository repository)
    : IRequestHandler<ListDocumentTypesQuery, Result<IReadOnlyCollection<DocumentTypeDto>>>
{
    private readonly IDocumentTypeRepository _repository = repository;

    public async ValueTask<Result<IReadOnlyCollection<DocumentTypeDto>>> Handle(
        ListDocumentTypesQuery request, CancellationToken cancellationToken)
    {
        var documentTypes = await _repository.ListAsync(
            new DocumentTypesListSpecification(request.ActiveOnly), cancellationToken);

        IReadOnlyCollection<DocumentTypeDto> items = documentTypes.Select(DocumentTypeMappers.ToDto).ToList();

        return Result<IReadOnlyCollection<DocumentTypeDto>>.Success(items);
    }
}
