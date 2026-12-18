using Ardalis.Result;
using Ardalis.SmartEnum;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Common;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Features.Interactions.Queries.GetInteractionFeed;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Interactions;

/// <summary>
/// The system-wide interaction feed: every module's recorded activity in one reverse-chronological page.
/// <para>
/// An unknown entity type is a 400 naming the valid ones rather than a quietly narrower feed — the same rule the
/// overview applies to <c>?modules=</c> and the catalogue directory to <c>?types=</c>. A caller who misspells a
/// type and receives an empty page has no way to tell that from a period in which nothing happened.
/// </para>
/// <para>
/// Gated by <c>srm:interactions.read</c> alone: an auditing right, granted by no resource permission and
/// granting none. Unlike the overview there is no second, per-member gate to apply here — the feed is one
/// answer, so it is either the caller's to read or it is not.
/// </para>
/// </summary>
public sealed class GetInteractionFeedEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<
        Ok<PagedResponse<InteractionFeedItemResponse>>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(InteractionApiRoutes.List);

        Policies(PermissionPolicy.For(SrmPermissions.Interactions.Read));
        Tags("Interactions");
        Summary(s => s.Summary =
            "Every SRM module's recorded activity in one paged feed, newest first, with an exact total. "
            + "?entityTypes= narrows which logs are read (a type left out is a log never touched); ?from=, "
            + "?to=, ?actorUserId= and ?action= narrow the rows. All optional and combinable. entityName is "
            + "the subject's name as it stands NOW and may be null; description is the text recorded at the "
            + "time. Requires srm:interactions.read, which no resource permission grants.");
    }

    public override async Task<Results<
        Ok<PagedResponse<InteractionFeedItemResponse>>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        var requested = Query<IEnumerable<string>>("entityTypes", isRequired: false)?.ToList();

        List<SrmModule>? entityTypes = null;
        if (requested is { Count: > 0 })
        {
            var unknown = requested
                .Where(name => !SmartEnum<SrmModule>.TryFromName(name, ignoreCase: true, out _))
                .ToList();

            if (unknown.Count > 0)
            {
                return TypedResults.Problem(
                    detail: $"Unknown entity type(s): {string.Join(", ", unknown)}. "
                            + $"Valid types: {string.Join(", ", SmartEnum<SrmModule>.List.Select(m => m.Name))}.",
                    statusCode: StatusCodes.Status400BadRequest);
            }

            // The caller's casing never reaches the response: the resolved member is what the feed is built
            // from, and it carries the canonical spelling.
            entityTypes = [.. requested.Select(name => SmartEnum<SrmModule>.FromName(name, ignoreCase: true))];
        }

        // Bound explicitly rather than through `Query<T>`, which maps an unparseable value to null — for a
        // filter that means "no bound" and "no actor", so a malformed value would silently widen the feed to
        // every row instead of narrowing it. The actor is the sharper case: an unreadable id would return
        // everybody's activity under the heading of one person's.
        var filters = new QueryFilterBinder(HttpContext);
        var from = filters.BindInstant("from");
        var to = filters.BindInstant("to");
        var actorUserId = filters.BindGuid("actorUserId");
        if (filters.HasErrors)
        {
            return filters.ToValidationProblem();
        }

        var query = new GetInteractionFeedQuery(
            Query<int?>("pageNumber", isRequired: false) ?? 1,
            Query<int?>("pageSize", isRequired: false) ?? 20,
            entityTypes,
            from,
            to,
            actorUserId,
            Query<string?>("action", isRequired: false));

        var result = await _mediator.Send(query, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(new PagedResponse<InteractionFeedItemResponse>(
                result.Value.Items
                    .Select(dto => new InteractionFeedItemResponse(
                        dto.Id, dto.EntityType, dto.EntityId, dto.EntityName, dto.Action, dto.Description,
                        dto.OccurredOnUtc,
                        dto.Actor is { } actor ? new UserRefResponse(actor.Id, actor.Name) : null))
                    .ToList(),
                result.Value.PageNumber,
                result.Value.PageSize,
                result.Value.TotalCount,
                result.Value.TotalPages)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
