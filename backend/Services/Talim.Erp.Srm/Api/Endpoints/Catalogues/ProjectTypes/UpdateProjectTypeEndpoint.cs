using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Catalogues.ProjectTypes.Commands.UpdateProjectType;
using Talim.Erp.Srm.Application.Features.Catalogues.ProjectTypes.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Catalogues.ProjectTypes;

public sealed class UpdateProjectTypeEndpoint(IMediator mediator)
    : Endpoint<UpdateProjectTypeRequest, Results<Ok<ProjectTypeResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Put(CatalogueApiRoutes.ProjectTypes.Update);
        Policies(PermissionPolicy.For(SrmPermissions.Catalogues.Manage));
        Tags("Catalogues");
        Summary(s => s.Summary = "Replaces a project type's editable fields in full.");
    }

    public override async Task<Results<Ok<ProjectTypeResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        UpdateProjectTypeRequest req, CancellationToken ct)
    {
        var command = new UpdateProjectTypeCommand(Route<Guid>("id"), req.Name, req.IsActive);
        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(ProjectTypeMappers.ToResponse(result.Value)),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
