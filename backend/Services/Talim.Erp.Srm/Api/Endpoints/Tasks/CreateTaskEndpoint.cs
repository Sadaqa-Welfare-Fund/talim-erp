using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Tasks.Commands.CreateTask;
using Talim.Erp.Srm.Application.Features.Tasks.Mappers;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Tasks;

public sealed class CreateTaskEndpoint(IMediator mediator)
    : Endpoint<CreateTaskRequest, Results<Created<TaskResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Post(TaskApiRoutes.Create);
        Policies(PermissionPolicy.For(SrmPermissions.Tasks.Manage));
        Tags("Tasks");
        Summary(s => s.Summary = "Creates a task (born Pending).");
    }

    public override async Task<Results<Created<TaskResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        CreateTaskRequest req, CancellationToken ct)
    {
        var command = new CreateTaskCommand(
            req.Title, req.DueAt, req.TaskTypeId, req.AssigneeUserId, req.Priority, req.Description,
            req.PartnerId, req.CampaignId, req.ProjectId, req.ContactId, req.TagIds);
        var result = await _mediator.Send(command, ct);

        return result.Status switch
        {
            // Built from the base rather than by substituting into the Get template: the template's id segment
            // carries a route constraint, so a placeholder replace would match nothing and quietly emit a
            // Location header still holding the placeholder.
            ResultStatus.Ok => TypedResults.Created(
                $"{TaskApiRoutes.Base}/{result.Value.Id}", TaskMappers.ToResponse(result.Value)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
