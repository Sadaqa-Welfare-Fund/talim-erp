using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Common;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Tasks.Mappers;
using Talim.Erp.Srm.Application.Features.Tasks.Queries.ListTasks;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Tasks;

public sealed class ListTasksEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<PagedResponse<TaskListItemResponse>>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(TaskApiRoutes.List);
        Policies(PermissionPolicy.For(SrmPermissions.Tasks.Read));
        Tags("Tasks");
        Summary(s => s.Summary =
            "Lists tasks (paged), filtered by search, status, priority, blocked, overdue, live, assignee, type, owner, tags and due dates.");
    }

    public override async Task<Results<Ok<PagedResponse<TaskListItemResponse>>, ValidationProblem, ProblemHttpResult>>
        ExecuteAsync(CancellationToken ct)
    {
        // Dates, not instants: the window covers whole UTC days and the caller sends `2026-07-29`
        // (`list-date-windows`). Bound explicitly rather than through `Query<DateOnly?>`, which maps an
        // unparseable value to null — for a filter that means "no bound", so a malformed date would silently
        // widen the result to every task instead of narrowing it.
        var dates = new DateOnlyQueryBinder(HttpContext);
        var dueFrom = dates.Bind("dueFrom");
        var dueTo = dates.Bind("dueTo");
        if (dates.HasErrors)
        {
            return dates.ToValidationProblem();
        }

        var query = new ListTasksQuery(
            Query<int?>("pageNumber", isRequired: false) ?? 1,
            Query<int?>("pageSize", isRequired: false) ?? 20,
            Query<string?>("search", isRequired: false),
            Query<string?>("status", isRequired: false),
            Query<string?>("priority", isRequired: false),
            Query<bool?>("blocked", isRequired: false),
            Query<bool?>("overdueOnly", isRequired: false),
            Ids("assigneeUserIds"), Ids("taskTypeIds"),
            Ids("partnerIds"), Ids("campaignIds"), Ids("projectIds"), Ids("contactIds"),
            Ids("tagIds"),
            dueFrom,
            dueTo,
            Query<bool?>("liveOnly", isRequired: false));

        var result = await _mediator.Send(query, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(new PagedResponse<TaskListItemResponse>(
                result.Value.Items.Select(TaskMappers.ToListItemResponse).ToList(),
                result.Value.PageNumber, result.Value.PageSize, result.Value.TotalCount, result.Value.TotalPages)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }

    private IReadOnlyList<Guid>? Ids(string name) => Query<IEnumerable<Guid>>(name, isRequired: false)?.ToList();
}
