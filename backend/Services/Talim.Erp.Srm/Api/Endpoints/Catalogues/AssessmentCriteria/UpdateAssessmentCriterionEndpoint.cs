using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.AssessmentCriteria.Commands.UpdateAssessmentCriterion;
using Talim.Erp.Srm.Application.Features.Catalogues.AssessmentCriteria.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.AssessmentCriteria;

public sealed class UpdateAssessmentCriterionEndpoint(IMediator mediator)
    : Endpoint<UpdateAssessmentCriterionRequest,
        Results<Ok<AssessmentCriterionResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Put(CatalogueApiRoutes.AssessmentCriteria.Update);
        Policies(PermissionPolicy.For(SrmPermissions.Catalogues.Manage));
        Tags("Catalogues");
        Summary(s => s.Summary =
            "Replaces an assessment criterion's editable fields in full, and retires or restores it through " +
            "its active state. The partner type is not among them — a criterion cannot be moved to another " +
            "type. There is no delete: a criterion stays on record so a rating against it always resolves.");
    }

    public override async Task<Results<Ok<AssessmentCriterionResponse>, ValidationProblem, ProblemHttpResult>>
        ExecuteAsync(UpdateAssessmentCriterionRequest req, CancellationToken ct)
    {
        var command = new UpdateAssessmentCriterionCommand(Route<Guid>("id"), req.Name, req.IsActive);
        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(AssessmentCriterionMappers.ToResponse(result.Value)),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
