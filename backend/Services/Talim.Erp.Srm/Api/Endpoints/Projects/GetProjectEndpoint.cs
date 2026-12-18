using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Projects.Mappers;
using Talim.Erp.Srm.Application.Features.Projects.Queries.GetProject;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Projects;

public sealed class GetProjectEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<ProjectResponse>, ProblemHttpResult>>
{
    public override void Configure()
    {
        Get(ProjectApiRoutes.Get);
        Policies(PermissionPolicy.For(SrmPermissions.Projects.Read));
        Tags("Projects");
        Summary(s => s.Summary = "Gets a project by id.");
    }

    public override async Task<Results<Ok<ProjectResponse>, ProblemHttpResult>> ExecuteAsync(CancellationToken ct)
    {
        var result = await mediator.Send(new GetProjectQuery(Route<Guid>("id")), ct);
        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(ProjectMappers.ToResponse(result.Value)),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            _ => result.ToProblem(),
        };
    }
}
