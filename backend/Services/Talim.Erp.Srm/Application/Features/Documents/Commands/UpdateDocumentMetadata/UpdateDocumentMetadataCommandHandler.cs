using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Documents.Mappers;

namespace Talim.Erp.Srm.Application.Features.Documents.Commands.UpdateDocumentMetadata;

/// <summary>
/// Edits the describing fields of an existing document. The load through the visibility-aware read is what makes
/// editing a removed document a deterministic not-found rather than a resurrection.
/// </summary>
public sealed class UpdateDocumentMetadataCommandHandler(
    IDocumentRepository repository,
    IDocumentTypeRepository documentTypes,
    IDocumentReferenceNameResolver names,
    ITagRepository tags)
    : IRequestHandler<UpdateDocumentMetadataCommand, Result<DocumentDto>>
{
    public async ValueTask<Result<DocumentDto>> Handle(UpdateDocumentMetadataCommand request, CancellationToken ct)
    {
        var document = await repository.GetVisibleByIdAsync(request.Id, ct);
        if (document is null)
        {
            return Result<DocumentDto>.NotFound($"Document with ID {request.Id} not found.");
        }

        if (!await documentTypes.ExistsAsync(request.DocumentTypeId!.Value, ct))
        {
            return Result<DocumentDto>.Invalid(new ValidationError
            {
                Identifier = nameof(request.DocumentTypeId),
                ErrorMessage = "The document type id does not exist.",
            });
        }

        // Held = what the loaded document carries (the by-id read includes the links), so a retired tag it already
        // has survives the edit; only a newly added one is refused.
        if (await TagAssignment.VerifyAsync(tags, request.TagIds, held: document.TagIds, ct) is { } tagError)
        {
            return Result<DocumentDto>.Invalid(tagError);
        }

        document.UpdateMetadata(request.Title, request.Description, request.DocumentTypeId!.Value);
        // A full replace like the rest of the edit: omitted clears.
        document.SetTags(request.TagIds);
        await repository.UpdateAsync(document, ct);

        var referenceNames = await names.ResolveAsync(document, request.IncludeNotes, ct);
        return Result<DocumentDto>.Success(DocumentMappers.ToDto(document, referenceNames));
    }
}
