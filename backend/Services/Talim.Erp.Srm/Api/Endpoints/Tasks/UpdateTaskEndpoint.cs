using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Tasks.Commands.UpdateTask;
using Talim.Erp.Srm.Application.Features.Tasks.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Tasks;

public sealed class UpdateTaskEndpoint(IMediator mediator)
    : Endpoint<UpdateTaskRequest, Results<Ok<TaskResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Put(TaskApiRoutes.Update);
        Policies(PermissionPolicy.For(SrmPermissions.Tasks.Manage));
        Tags("Tasks");
        Summary(s => s.Summary = "Replaces a task's editable fields in full (never its status).");
    }

    public override async Task<Results<Ok<TaskResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        UpdateTaskRequest req, CancellationToken ct)
    {
        var command = new UpdateTaskCommand(
            Route<Guid>("id"), req.Title, req.DueAt, req.TaskTypeId, req.AssigneeUserId, req.Priority,
            req.Description, req.PartnerId, req.CampaignId, req.ProjectId, req.ContactId, req.TagIds);
        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(TaskMappers.ToResponse(result.Value)),
            ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
