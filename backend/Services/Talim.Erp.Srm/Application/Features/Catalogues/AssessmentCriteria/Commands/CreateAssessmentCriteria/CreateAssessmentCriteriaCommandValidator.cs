using FluentValidation;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.AssessmentCriteria.Commands.CreateAssessmentCriteria;

/// <summary>
/// The aggregate guards the same things, but it does so with GuardClauses, which throw. Validating here turns
/// a bad payload into a 400 with a field message instead of a 500. Whether the partner type actually exists
/// needs a query, so it is stateful and stays in the handler.
/// </summary>
public sealed class CreateAssessmentCriteriaCommandValidator : AbstractValidator<CreateAssessmentCriteriaCommand>
{
    public CreateAssessmentCriteriaCommandValidator()
    {
        RuleFor(c => c.PartnerTypeId).NotEmpty();

        RuleFor(c => c.Names).NotEmpty();

        RuleForEach(c => c.Names)
            .NotEmpty().WithMessage("Assessment criterion name is required.")
            .MaximumLength(AssessmentCriterion.MaxNameLength);
    }
}
