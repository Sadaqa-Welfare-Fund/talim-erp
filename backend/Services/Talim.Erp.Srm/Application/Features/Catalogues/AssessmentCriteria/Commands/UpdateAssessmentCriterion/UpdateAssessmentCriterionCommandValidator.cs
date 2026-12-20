using FluentValidation;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.AssessmentCriteria.Commands.UpdateAssessmentCriterion;

public sealed class UpdateAssessmentCriterionCommandValidator : AbstractValidator<UpdateAssessmentCriterionCommand>
{
    public UpdateAssessmentCriterionCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();

        RuleFor(c => c.Name)
            .NotEmpty()
            .MaximumLength(AssessmentCriterion.MaxNameLength);
    }
}
