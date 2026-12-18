using FluentValidation;
using Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.DocumentTypes.Commands.UpdateDocumentType;

public sealed class UpdateDocumentTypeCommandValidator : AbstractValidator<UpdateDocumentTypeCommand>
{
    public UpdateDocumentTypeCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.Name)
            .NotEmpty().WithMessage("Document type name is required.")
            .MaximumLength(DocumentType.MaxNameLength);
        RuleFor(c => c.Description).MaximumLength(DocumentType.MaxDescriptionLength);
    }
}
