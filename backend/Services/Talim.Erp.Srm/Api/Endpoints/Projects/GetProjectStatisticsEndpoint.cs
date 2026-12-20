using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Projects.Mappers;
using Talim.Erp.Srm.Application.Features.Projects.Queries.GetProjectStatistics;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Projects;

public sealed class GetProjectStatisticsEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<ProjectStatisticsResponse>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(ProjectApiRoutes.Statistics);
        Policies(PermissionPolicy.For(SrmPermissions.Projects.Read));
        Tags("Projects");
        Summary(s => s.Summary =
            "Project counts across every project: the total, the paused and delayed scalars, the beneficiary and "
            + "target sums, and four partitions (status, priority, type, country). Every byX partition sums to "
            + "the total; there is no tally, since every project reference is to-one. `beneficiaries` and "
            + "`targetQuantity` are sums of a column, not counts of rows — projects recording no value contribute "
            + "zero. `delayed` is counted against the moment the response was produced, so it moves with the "
            + "clock. Takes no parameters; filters and paging sent anyway are ignored, not rejected.");
    }

    public override async Task<Results<Ok<ProjectStatisticsResponse>, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        var result = await _mediator.Send(new GetProjectStatisticsQuery(), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(ProjectMappers.ToStatisticsResponse(result.Value)),
            _ => result.ToProblem(),
        };
    }
}
