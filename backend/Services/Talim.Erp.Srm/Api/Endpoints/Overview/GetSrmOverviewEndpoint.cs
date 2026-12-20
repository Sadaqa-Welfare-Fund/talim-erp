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
using Talim.Erp.Srm.Application.Features.Overview.Mappers;
using Talim.Erp.Srm.Application.Features.Overview.Queries.GetSrmOverview;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Overview;

/// <summary>
/// The composite: every module's statistics in one request, for a dashboard that renders one screen.
/// <para>
/// Two things are resolved here rather than in the handler, because both are HTTP outcomes. An unknown module
/// name is a 400 naming the valid ones — a response quietly missing a key renders an empty card and gives nobody
/// a reason why, which is the rule the catalogue directory applies to its <c>?types=</c>. And a module the caller
/// named but may not read is a 403: an explicit request that cannot be honoured is an error, whereas a module
/// they never mentioned is simply not part of "what I can see".
/// </para>
/// </summary>
public sealed class GetSrmOverviewEndpoint(IMediator mediator, ICurrentUserPermissions permissions)
    : EndpointWithoutRequest<Results<Ok<SrmOverviewResponse>, ForbidHttpResult, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;
    private readonly ICurrentUserPermissions _permissions = permissions;

    public override void Configure()
    {
        Get(SrmApiRoutes.Overview);

        // The door, not the contents. Each module's own read decides whether its member appears — a caller with
        // access and one module's read gets one member, not a 403.
        Policies(PermissionPolicy.For(SrmPermissions.Access));
        Tags("Overview");
        Summary(s => s.Summary =
            "Every SRM module's statistics in one response. ?modules= selects which to include and which to "
            + "query; omitting it returns everything the caller may read. Requires srm.access, plus each "
            + "module's own read for its member to appear — a module you cannot read is absent when unnamed and "
            + "a 403 when named. An absent member means 'not requested or not permitted', never zero. "
            + "generatedAt is the instant the composite read its clock and the instant projects.delayed and "
            + "tasks.overdue were counted against.");
    }

    public override async Task<Results<Ok<SrmOverviewResponse>, ForbidHttpResult, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        var requested = Query<IEnumerable<string>>("modules", isRequired: false)?.ToList();

        // Absent means everything the caller may read. The caller's casing never becomes a payload key: the
        // module resolved from the name is what the response is built from, and it carries the canonical
        // spelling.
        List<SrmModule> named;
        if (requested is null or { Count: 0 })
        {
            named = [.. SmartEnum<SrmModule>.List];
        }
        else
        {
            var unknown = requested
                .Where(name => !SmartEnum<SrmModule>.TryFromName(name, ignoreCase: true, out _))
                .ToList();

            if (unknown.Count > 0)
            {
                return TypedResults.Problem(
                    detail: $"Unknown module(s): {string.Join(", ", unknown)}. "
                            + $"Valid modules: {string.Join(", ", SmartEnum<SrmModule>.List.Select(m => m.Name))}.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            named = [.. requested
                .Select(name => SmartEnum<SrmModule>.FromName(name, ignoreCase: true))
                .Distinct()];
        }

        var permitted = new List<SrmModule>();
        foreach (var module in named)
        {
            if (await _permissions.HasPermissionAsync(module.ReadPermission, ct))
            {
                permitted.Add(module);
                continue;
            }

            // Named but not permitted: refuse rather than omit. Unnamed and not permitted simply never reaches
            // here, because the caller asked for "what is available" and this module is not.
            if (requested is not null and not { Count: 0 })
            {
                return TypedResults.Forbid();
            }
        }

        var result = await _mediator.Send(new GetSrmOverviewQuery(permitted), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(SrmOverviewMappers.ToResponse(result.Value)),
            _ => result.ToProblem(),
        };
    }
}
