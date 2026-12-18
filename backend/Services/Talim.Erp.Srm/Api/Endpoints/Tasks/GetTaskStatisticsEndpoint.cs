using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Tasks.Mappers;
using Talim.Erp.Srm.Application.Features.Tasks.Queries.GetTaskStatistics;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Tasks;

public sealed class GetTaskStatisticsEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<TaskStatisticsResponse>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(TaskApiRoutes.Statistics);
        Policies(PermissionPolicy.For(SrmPermissions.Tasks.Read));
        Tags("Tasks");
        Summary(s => s.Summary =
            "Task counts across every task: the total, the blocked and overdue scalars, four partitions (status, "
            + "priority, type, and the kind of thing that owns the task) and the tag tally. Every byX partition "
            + "sums to the total — byOwnerKind included, since a task hangs off exactly one owner. withTag does "
            + "not. `blocked` and `overdue` deliberately overlap: a blocked task past its due date is both, and "
            + "that is the most urgent item on a board rather than an inconsistency. `overdue` is counted against "
            + "the moment the response was produced. Takes no parameters; filters and paging sent anyway are "
            + "ignored, not rejected.");
    }

    public override async Task<Results<Ok<TaskStatisticsResponse>, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        var result = await _mediator.Send(new GetTaskStatisticsQuery(), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(TaskMappers.ToStatisticsResponse(result.Value)),
            _ => result.ToProblem(),
        };
    }
}
