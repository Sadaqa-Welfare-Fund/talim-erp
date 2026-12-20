using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Tasks.Commands.SetTaskBlock;
using Talim.Erp.Srm.Application.Features.Tasks.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Tasks;

/// <summary>The impediment axis, deliberately outside the status router: the router names statuses, and
/// blocking is not one — the same reason <c>PauseProjectEndpoint</c> sits beside its own router.</summary>
public sealed class SetTaskBlockEndpoint(IMediator mediator)
    : Endpoint<SetTaskBlockRequest, Results<Ok<TaskResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Put(TaskApiRoutes.Block);
        Policies(PermissionPolicy.For(SrmPermissions.Tasks.Manage));
        Tags("Tasks");
        Summary(s => s.Summary = "Blocks or unblocks a task (idempotent, independent of its status).");
    }

    public override async Task<Results<Ok<TaskResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        SetTaskBlockRequest req, CancellationToken ct)
    {
        var result = await _mediator.Send(
            new SetTaskBlockCommand(Route<Guid>("id"), req.IsBlocked, req.Reason), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(TaskMappers.ToResponse(result.Value)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            _ => result.ToProblem(),
        };
    }
}
