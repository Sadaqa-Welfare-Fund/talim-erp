using FluentValidation;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Tags.Commands.CreateTags;

public sealed class CreateTagsCommandValidator : AbstractValidator<CreateTagsCommand>
{
    public CreateTagsCommandValidator()
    {
        RuleFor(c => c.Names).NotEmpty();

        RuleForEach(c => c.Names)
            .NotEmpty().WithMessage("Tag name is required.")
            .MaximumLength(Tag.MaxNameLength);
    }
}
