using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Common;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Projects.Mappers;
using Talim.Erp.Srm.Application.Features.Projects.Queries.ListProjects;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Projects;

public sealed class ListProjectsEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<PagedResponse<ProjectListItemResponse>>, ValidationProblem, ProblemHttpResult>>
{
    public override void Configure()
    {
        Get(ProjectApiRoutes.List);
        Policies(PermissionPolicy.For(SrmPermissions.Projects.Read));
        Tags("Projects");
        Summary(s => s.Summary = "Lists projects (paged), filtered by search, status, priority, campaign, partner, country, type, tags and dates. "
            + "The id filters widen (projects of any of them); tagIds narrows (projects carrying every one).");
    }

    public override async Task<Results<Ok<PagedResponse<ProjectListItemResponse>>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        // Dates, not instants — whole UTC days, per `list-date-windows`. Bound explicitly because the
        // framework binder maps an unparseable value to null, which for a filter drops the bound entirely.
        var dates = new DateOnlyQueryBinder(HttpContext);
        var from = dates.Bind("from");
        var to = dates.Bind("to");
        if (dates.HasErrors)
        {
            return dates.ToValidationProblem();
        }

        var query = new ListProjectsQuery(
            Query<int?>("pageNumber", isRequired: false) ?? 1,
            Query<int?>("pageSize", isRequired: false) ?? 20,
            Query<string?>("search", isRequired: false),
            Query<string?>("status", isRequired: false),
            Query<string?>("priority", isRequired: false),
            Ids("campaignIds"), Ids("partnerIds"), Ids("countryIds"), Ids("projectTypeIds"),
            from,
            to,
            Ids("tagIds"));
        var result = await mediator.Send(query, ct);
        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(new PagedResponse<ProjectListItemResponse>(
                result.Value.Items.Select(ProjectMappers.ToListItemResponse).ToList(),
                result.Value.PageNumber, result.Value.PageSize, result.Value.TotalCount, result.Value.TotalPages)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }

    private IReadOnlyList<Guid>? Ids(string name) => Query<IEnumerable<Guid>>(name, isRequired: false)?.ToList();
}
