using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Tasks.Mappers;
using Talim.Erp.Srm.Application.Features.Tasks.Queries.GetTask;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Tasks;

public sealed class GetTaskEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<TaskResponse>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(TaskApiRoutes.Get);
        Policies(PermissionPolicy.For(SrmPermissions.Tasks.Read));
        Tags("Tasks");
        Summary(s => s.Summary = "Gets a task by id.");
    }

    public override async Task<Results<Ok<TaskResponse>, ProblemHttpResult>> ExecuteAsync(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetTaskQuery(Route<Guid>("id")), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(TaskMappers.ToResponse(result.Value)),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            _ => result.ToProblem(),
        };
    }
}
