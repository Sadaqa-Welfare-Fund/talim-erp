using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Projects.Commands.UpdateProject;
using Talim.Erp.Srm.Application.Features.Projects.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Projects;

public sealed class UpdateProjectEndpoint(IMediator mediator)
    : Endpoint<UpdateProjectRequest, Results<Ok<ProjectResponse>, ValidationProblem, ProblemHttpResult>>
{
    public override void Configure()
    {
        Put(ProjectApiRoutes.Update);
        Policies(PermissionPolicy.For(SrmPermissions.Projects.Manage));
        Tags("Projects");
        Summary(s => s.Summary = "Replaces a project's editable details (title, priority, region, description, manager).");
    }

    public override async Task<Results<Ok<ProjectResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        UpdateProjectRequest req, CancellationToken ct)
    {
        var command = new UpdateProjectCommand(Route<Guid>("id"), req.Title, req.IsOngoing, req.StartDate, req.EndDate, req.Priority, req.PartnerId, req.CityId, req.Description, req.ManagerUserId, req.TargetQty, req.BeneficiaryCount, req.TagIds);
        var result = await mediator.Send(command, ct);
        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(ProjectMappers.ToResponse(result.Value)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            _ => result.ToProblem(),
        };
    }
}
