using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Features.Interactions.Queries.GetInteractionActions;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Interactions;

/// <summary>
/// The action vocabulary behind the feed's <c>?action=</c> filter.
/// <para>
/// Takes no parameters and returns everything. It describes what the logs hold, not what is in the reader's
/// current page — an action recorded once last year is still a legal filter value, and that is exactly when
/// somebody goes looking for it.
/// </para>
/// <para>
/// Gated by the feed's own permission: knowing which acts the system records is knowing what it records.
/// </para>
/// </summary>
public sealed class GetInteractionActionsEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<IReadOnlyList<InteractionActionResponse>>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(InteractionApiRoutes.Actions);

        Policies(PermissionPolicy.For(SrmPermissions.Interactions.Read));
        Tags("Interactions");
        Summary(s => s.Summary =
            "The action codes the activity logs hold, each naming the entity types that record it. Takes no "
            + "parameters: it describes the vocabulary, not the current feed. Populates the feed's ?action= "
            + "filter, and lets a client narrow the offered actions to the entity types already selected. "
            + "Requires srm:interactions.read.");
    }

    public override async Task<Results<Ok<IReadOnlyList<InteractionActionResponse>>, ProblemHttpResult>>
        ExecuteAsync(CancellationToken ct)
    {
        var result = await _mediator.Send(new GetInteractionActionsQuery(), ct);

        if (result.Status != ResultStatus.Ok)
        {
            return result.ToProblem();
        }

        IReadOnlyList<InteractionActionResponse> actions = result.Value
            .Select(dto => new InteractionActionResponse(dto.Action, dto.EntityTypes))
            .ToList();

        return TypedResults.Ok(actions);
    }
}
