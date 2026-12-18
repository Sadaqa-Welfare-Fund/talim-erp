using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Tasks.Commands.ChangeTaskStatus;
using Talim.Erp.Srm.Application.Features.Tasks.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Tasks;

public sealed class ChangeTaskStatusEndpoint(IMediator mediator)
    : Endpoint<ChangeTaskStatusRequest, Results<Ok<TaskResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Put(TaskApiRoutes.ChangeStatus);
        Policies(PermissionPolicy.For(SrmPermissions.Tasks.Manage));
        Tags("Tasks");
        Summary(s => s.Summary = "Moves a task to the named status through its guarded transition.");
    }

    public override async Task<Results<Ok<TaskResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        ChangeTaskStatusRequest req, CancellationToken ct)
    {
        var result = await _mediator.Send(
            new ChangeTaskStatusCommand(Route<Guid>("id"), req.Status, req.Reason), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(TaskMappers.ToResponse(result.Value)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            _ => result.ToProblem(),
        };
    }
}
