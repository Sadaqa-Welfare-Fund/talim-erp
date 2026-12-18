using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.DocumentTypes.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.DocumentTypes.Commands.UpdateDocumentType;

/// <summary>Loads the document type, full-replaces its editable fields and persists. NotFound on unknown id,
/// Invalid on a name collision with a different document type.
/// <para>
/// Deactivating rather than deleting is the only retirement path, and the foreign key from Documents is what
/// holds anyone to it: a type already filed against cannot be removed, so a document keeps naming the type it
/// was filed under however the catalogue moves on.
/// </para></summary>
public sealed class UpdateDocumentTypeCommandHandler(IDocumentTypeRepository repository)
    : IRequestHandler<UpdateDocumentTypeCommand, Result<DocumentTypeDto>>
{
    private readonly IDocumentTypeRepository _repository = repository;

    public async ValueTask<Result<DocumentTypeDto>> Handle(
        UpdateDocumentTypeCommand request, CancellationToken cancellationToken)
    {
        var documentType = await _repository.GetByIdAsync(request.Id, cancellationToken);
        if (documentType is null)
        {
            return Result<DocumentTypeDto>.NotFound();
        }

        var existing = await _repository.FirstOrDefaultAsync(
            new DocumentTypeByNameSpecification(request.Name), cancellationToken);
        if (existing is not null && existing.Id != documentType.Id)
        {
            return Result<DocumentTypeDto>.Invalid(new ValidationError
            {
                Identifier = nameof(request.Name),
                ErrorMessage = $"A document type named '{request.Name.Trim()}' already exists.",
            });
        }

        documentType.Update(request.Name, request.Description, request.IsActive);
        await _repository.UpdateAsync(documentType, cancellationToken);

        return Result<DocumentTypeDto>.Success(DocumentTypeMappers.ToDto(documentType));
    }
}
