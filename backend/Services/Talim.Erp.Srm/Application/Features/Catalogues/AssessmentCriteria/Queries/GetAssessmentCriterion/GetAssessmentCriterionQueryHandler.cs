using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.AssessmentCriteria.Mappers;

namespace Talim.Erp.Srm.Application.Features.Catalogues.AssessmentCriteria.Queries.GetAssessmentCriterion;

public sealed class GetAssessmentCriterionQueryHandler(IAssessmentCriterionRepository repository)
    : IRequestHandler<GetAssessmentCriterionQuery, Result<AssessmentCriterionDto>>
{
    private readonly IAssessmentCriterionRepository _repository = repository;

    public async ValueTask<Result<AssessmentCriterionDto>> Handle(
        GetAssessmentCriterionQuery request, CancellationToken cancellationToken)
    {
        var criterion = await _repository.GetByIdAsync(request.Id, cancellationToken);

        return criterion is null
            ? Result<AssessmentCriterionDto>.NotFound()
            : Result<AssessmentCriterionDto>.Success(AssessmentCriterionMappers.ToDto(criterion));
    }
}
