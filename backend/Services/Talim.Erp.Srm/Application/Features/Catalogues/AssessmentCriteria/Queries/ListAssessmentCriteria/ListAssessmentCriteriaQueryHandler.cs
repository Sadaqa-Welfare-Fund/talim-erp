using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.AssessmentCriteria.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.AssessmentCriteria.Queries.ListAssessmentCriteria;

public sealed class ListAssessmentCriteriaQueryHandler(IAssessmentCriterionRepository repository)
    : IRequestHandler<ListAssessmentCriteriaQuery, Result<IReadOnlyCollection<AssessmentCriterionDto>>>
{
    private readonly IAssessmentCriterionRepository _repository = repository;

    public async ValueTask<Result<IReadOnlyCollection<AssessmentCriterionDto>>> Handle(
        ListAssessmentCriteriaQuery request, CancellationToken cancellationToken)
    {
        var criteria = await _repository.ListAsync(
            new AssessmentCriteriaListSpecification(request.PartnerTypeId, request.ActiveOnly), cancellationToken);

        IReadOnlyCollection<AssessmentCriterionDto> items =
            criteria.Select(AssessmentCriterionMappers.ToDto).ToList();

        return Result<IReadOnlyCollection<AssessmentCriterionDto>>.Success(items);
    }
}
