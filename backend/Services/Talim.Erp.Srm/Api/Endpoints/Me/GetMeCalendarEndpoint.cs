using Ardalis.Result;
using Ardalis.SmartEnum;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Features.Me.Mappers;
using Talim.Erp.Srm.Application.Features.Me.Queries.GetMeCalendar;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Me;

/// <summary>
/// The current user's calendar: their tasks by due date and the projects and campaigns they manage by end date,
/// over a half-open <c>[from, to)</c> window. Opens on <c>srm.access</c>, like <c>GetMeOverviewEndpoint</c>; unlike
/// it, each module's own read decides whether that module's items appear, because every item links to a screen
/// that needs that read. The readable modules are resolved here, as <c>SearchRecordsEndpoint</c> does, and handed
/// to the query — the handler holds no permission logic. A module the caller cannot read is silently omitted.
/// </summary>
public sealed class GetMeCalendarEndpoint(IMediator mediator, ICurrentUserPermissions permissions)
    : EndpointWithoutRequest<Results<Ok<MeCalendarResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;
    private readonly ICurrentUserPermissions _permissions = permissions;

    public override void Configure()
    {
        Get(SrmApiRoutes.MeCalendar);
        Policies(PermissionPolicy.For(SrmPermissions.Access));
        Tags("Overview");
        Summary(s => s.Summary =
            "The current user's calendar over [from, to): tasks assigned to them (pinned by due date) and the "
            + "projects and campaigns they manage (pinned by end date), excluding terminal statuses and projects "
            + "with no end date. from and to are ISO-8601 instants, both required, from < to, at most 62 days "
            + "apart (400 otherwise). Requires srm.access; a module's items appear only with its own read "
            + "permission. Ordered by date, kind, id; not paged. All times UTC.");
    }

    public override async Task<Results<Ok<MeCalendarResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        var granted = await _permissions.GetPermissionsAsync(ct);
        var readable = SmartEnum<SrmModule>.List.Where(m => granted.Contains(m.ReadPermission)).ToList();

        // Nullable: a missing (or unparseable) bound is null, not default, and the validator refuses it.
        var result = await _mediator.Send(
            new GetMeCalendarQuery(
                Query<DateTimeOffset?>("from", isRequired: false),
                Query<DateTimeOffset?>("to", isRequired: false),
                readable),
            ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(MeCalendarMappers.ToResponse(result.Value)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
