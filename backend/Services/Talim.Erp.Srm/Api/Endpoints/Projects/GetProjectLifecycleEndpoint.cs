using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Projects.Queries.GetProjectLifecycle;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Projects;

public sealed class GetProjectLifecycleEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<ProjectLifecycleResponse>, ProblemHttpResult>>
{
    public override void Configure()
    {
        Get(ProjectApiRoutes.Lifecycle);
        Policies(PermissionPolicy.For(SrmPermissions.Projects.Read));
        Tags("Projects");
        Summary(s => s.Summary = "Gets a project's lifecycle: its status transitions, oldest first.");
    }

    public override async Task<Results<Ok<ProjectLifecycleResponse>, ProblemHttpResult>> ExecuteAsync(CancellationToken ct)
    {
        var result = await mediator.Send(new GetProjectLifecycleQuery(Route<Guid>("id")), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(new ProjectLifecycleResponse(
                result.Value.Entries
                    .Select(e => new ProjectLifecycleEntryResponse(
                        e.Status, e.OccurredOnUtc,
                        e.Actor is { } actor ? new UserRefResponse(actor.Id, actor.Name) : null))
                    .ToList(),
                result.Value.RejectionReason,
                result.Value.CancellationReason)),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            _ => result.ToProblem(),
        };
    }
}
