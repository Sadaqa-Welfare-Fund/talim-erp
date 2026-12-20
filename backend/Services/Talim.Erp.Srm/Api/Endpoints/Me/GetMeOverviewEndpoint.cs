using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Me.Mappers;
using Talim.Erp.Srm.Application.Features.Me.Queries.GetMeOverview;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Me;

/// <summary>
/// The current user's home dashboard: their own tasks and projects, with the items about to come due. Sibling of
/// the system-wide <c>GetSrmOverviewEndpoint</c>, but scoped to the caller — so it gates on <c>srm.access</c>
/// alone, takes no query, and always returns both sections. The user is resolved inside the query from the
/// request's identity; an unprovisioned caller gets an empty dashboard, not an error.
/// </summary>
public sealed class GetMeOverviewEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<MeOverviewResponse>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(SrmApiRoutes.MeOverview);
        Policies(PermissionPolicy.For(SrmPermissions.Access));
        Tags("Overview");
        Summary(s => s.Summary =
            "The current user's home dashboard: their own tasks (open, overdue, blocked, and the next few due "
            + "within 7 days) and their own projects (total, active, delayed, and the next few ending within 7 "
            + "days). Scoped to the caller — takes no parameters and returns both sections. Requires srm.access. "
            + "generatedAt is the instant both sections were counted against and the due-soon windows measured "
            + "from. All times UTC.");
    }

    public override async Task<Results<Ok<MeOverviewResponse>, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        var result = await _mediator.Send(new GetMeOverviewQuery(), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(MeOverviewMappers.ToResponse(result.Value)),
            _ => result.ToProblem(),
        };
    }
}
