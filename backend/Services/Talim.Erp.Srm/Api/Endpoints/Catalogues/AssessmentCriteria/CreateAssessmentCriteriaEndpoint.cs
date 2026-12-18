using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.AssessmentCriteria.Commands.CreateAssessmentCriteria;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.AssessmentCriteria;

/// <summary>Bulk-creates assessment criteria for the partner type in the route from a top-level JSON array;
/// skips existing; responds 201 no body.</summary>
public sealed class CreateAssessmentCriteriaEndpoint(IMediator mediator)
    : Endpoint<CreateAssessmentCriteriaRequest, Results<Created, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Post(CatalogueApiRoutes.AssessmentCriteria.Create);
        Policies(PermissionPolicy.For(SrmPermissions.Catalogues.Manage));
        Tags("Catalogues");
        Summary(s => s.Summary =
            "Creates one or more assessment criteria for the partner type in the route. A criterion is always " +
            "created under a partner type and cannot be moved afterwards. Names already present under that " +
            "partner type are skipped without being reported; the same name under a different partner type is " +
            "a separate criterion and is created.");
    }

    public override async Task<Results<Created, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        CreateAssessmentCriteriaRequest req, CancellationToken ct)
    {
        var command = new CreateAssessmentCriteriaCommand(
            Route<Guid>("partnerTypeId"),
            req.Select(i => i.Name).ToList());

        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Created(),
            // Covers an unknown partner type as well as a bad payload: both are inputs the caller fixes.
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
