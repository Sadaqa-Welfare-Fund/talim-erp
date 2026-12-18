using FluentValidation;
using Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.DocumentTypes.Commands.CreateDocumentTypes;

public sealed class CreateDocumentTypesCommandValidator : AbstractValidator<CreateDocumentTypesCommand>
{
    public CreateDocumentTypesCommandValidator()
    {
        RuleFor(c => c.Items).NotEmpty();

        RuleForEach(c => c.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.Name)
                .NotEmpty().WithMessage("Document type name is required.")
                .MaximumLength(DocumentType.MaxNameLength);
            item.RuleFor(i => i.Description).MaximumLength(DocumentType.MaxDescriptionLength);
        });
    }
}
