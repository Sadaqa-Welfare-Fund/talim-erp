using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.DocumentTypes.Mappers;

namespace Talim.Erp.Srm.Application.Features.Catalogues.DocumentTypes.Queries.GetDocumentType;

public sealed class GetDocumentTypeQueryHandler(IDocumentTypeRepository repository)
    : IRequestHandler<GetDocumentTypeQuery, Result<DocumentTypeDto>>
{
    private readonly IDocumentTypeRepository _repository = repository;

    public async ValueTask<Result<DocumentTypeDto>> Handle(
        GetDocumentTypeQuery request, CancellationToken cancellationToken)
    {
        var documentType = await _repository.GetByIdAsync(request.Id, cancellationToken);

        return documentType is null
            ? Result<DocumentTypeDto>.NotFound()
            : Result<DocumentTypeDto>.Success(DocumentTypeMappers.ToDto(documentType));
    }
}
