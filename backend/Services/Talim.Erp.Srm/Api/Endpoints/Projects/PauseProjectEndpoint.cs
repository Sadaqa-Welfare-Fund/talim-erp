using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Projects.Commands.SetProjectPause;
using Talim.Erp.Srm.Application.Features.Projects.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Projects;

public sealed class PauseProjectEndpoint(IMediator mediator)
    : Endpoint<PauseProjectRequest, Results<Ok<ProjectResponse>, ValidationProblem, ProblemHttpResult>>
{
    public override void Configure()
    {
        Post(ProjectApiRoutes.Pause);
        Policies(PermissionPolicy.For(SrmPermissions.Projects.Manage));
        Tags("Projects");
    }

    public override async Task<Results<Ok<ProjectResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        PauseProjectRequest req, CancellationToken ct)
    {
        var result = await mediator.Send(new SetProjectPauseCommand(Route<Guid>("id"), req.IsPaused, req.Reason), ct);
        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(ProjectMappers.ToResponse(result.Value)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            _ => result.ToProblem(),
        };
    }
}
