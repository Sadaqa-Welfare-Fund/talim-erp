using FluentValidation;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Domain.Documents.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Documents.Commands.UpdateDocumentMetadata;

public sealed class UpdateDocumentMetadataCommandValidator : AbstractValidator<UpdateDocumentMetadataCommand>
{
    public UpdateDocumentMetadataCommandValidator()
    {
        RuleFor(c => c.Title).NotEmpty().MaximumLength(Document.MaxTitleLength);
        RuleFor(c => c.TagIds).Must(TagAssignment.WithinCap).WithMessage(TagAssignment.TooManyTagsMessage);
        RuleFor(c => c.Description).MaximumLength(Document.MaxDescriptionLength);

        RuleFor(c => c.DocumentTypeId).Must(id => id is { } v && v != Guid.Empty)
            .WithMessage("Document type is required.");

        // No owner rule here, and its absence is the point: this command carries no owner. The exactly-one
        // invariant was settled at upload and cannot be disturbed by an edit, so there is nothing to re-check.
    }
}
