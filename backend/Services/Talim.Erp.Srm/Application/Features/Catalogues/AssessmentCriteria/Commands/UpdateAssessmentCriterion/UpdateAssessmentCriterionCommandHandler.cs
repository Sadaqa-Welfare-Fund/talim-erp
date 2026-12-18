using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.AssessmentCriteria.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.AssessmentCriteria.Commands.UpdateAssessmentCriterion;

/// <summary>Loads the criterion, full-replaces its editable fields and persists. NotFound on unknown id,
/// Invalid on a name collision with a different criterion <em>of the same partner type</em>.</summary>
public sealed class UpdateAssessmentCriterionCommandHandler(IAssessmentCriterionRepository repository)
    : IRequestHandler<UpdateAssessmentCriterionCommand, Result<AssessmentCriterionDto>>
{
    private readonly IAssessmentCriterionRepository _repository = repository;

    public async ValueTask<Result<AssessmentCriterionDto>> Handle(
        UpdateAssessmentCriterionCommand request, CancellationToken cancellationToken)
    {
        var criterion = await _repository.GetByIdAsync(request.Id, cancellationToken);
        if (criterion is null)
        {
            return Result<AssessmentCriterionDto>.NotFound();
        }

        // Scoped to the criterion's own partner type — which is read off the loaded row rather than taken from
        // the request, because the parent link is immutable and the caller never supplies it.
        var existing = await _repository.FirstOrDefaultAsync(
            new AssessmentCriterionByNameSpecification(criterion.PartnerTypeId, request.Name), cancellationToken);
        if (existing is not null && existing.Id != criterion.Id)
        {
            return Result<AssessmentCriterionDto>.Invalid(new ValidationError
            {
                Identifier = nameof(request.Name),
                ErrorMessage =
                    $"An assessment criterion named '{request.Name.Trim()}' already exists for this partner type.",
            });
        }

        criterion.Update(request.Name, request.IsActive);
        await _repository.UpdateAsync(criterion, cancellationToken);

        return Result<AssessmentCriterionDto>.Success(AssessmentCriterionMappers.ToDto(criterion));
    }
}
