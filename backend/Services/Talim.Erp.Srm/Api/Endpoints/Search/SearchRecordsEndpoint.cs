using Ardalis.Result;
using Ardalis.SmartEnum;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Features.Search.Queries.SearchRecords;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Search;

/// <summary>
/// The /search page: one paged list across the selected types, a type facet and a sort.
/// <para>
/// Opens on <c>srm.access</c>; the readable types are resolved here from the caller's permissions, exactly as the
/// overview does, and handed to the query — the handler holds no permission logic. Unlike the overview, a named
/// type the caller cannot read is not a 403: it is dropped and echoed in <c>ignoredTypes</c>, so a stale link or a
/// saved search survives a permission change. An unknown type name is still a 400.
/// </para>
/// <para>A POST because change 4 puts a filter tree in the body; it is a read (no transaction, safe to retry).
/// </para>
/// </summary>
public sealed class SearchRecordsEndpoint(
    IMediator mediator, ICurrentUserPermissions permissions, ICurrentUserContext currentUser)
    : Endpoint<SearchRecordsRequest, Results<Ok<SearchResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;
    private readonly ICurrentUserPermissions _permissions = permissions;
    private readonly ICurrentUserContext _currentUser = currentUser;

    public override void Configure()
    {
        Post(SearchApiRoutes.Search);

        // The door, not the contents: each type's own read decides whether its rows, facet bucket and parent
        // labels appear.
        Policies(PermissionPolicy.For(SrmPermissions.Access));
        Tags("Search");
        Summary(s => s.Summary =
            "Global search across SRM records, paged, with facets. q is optional (max 200 characters, max "
            + "8 words); without a usable word it browses by most recently updated. types narrows to SRM module "
            + "names (unknown name = 400; a type you cannot read is dropped and listed in ignoredTypes). sort is "
            + "relevance | updated, defaulting to relevance when q has words and updated otherwise; relevance "
            + "without words falls back to updated. pageNumber * pageSize must not exceed 1000. filter is an "
            + "optional tree { match: all|any, conditions: [ {field, operator, values} | {group: {match, "
            + "conditions}} ] }: one level of groups, at most 20 field conditions and 50 values per condition; "
            + "each item of values is a string (id, status or Type:Status, priority, yyyy-MM-dd day, or me) or a "
            + "boolean (true/false, also accepted as a string); "
            + "an unknown field, operator, value or status is a 400 on its path. Unknown body members are "
            + "refused (400). facets.types counts every readable type ignoring types; facets.tags, countries and "
            + "responsible ({id, name, count}) and facets.status ({key, displayName, count}; only when exactly one "
            + "type is selected) count the listed rows, top 10 each. Requires srm.access plus each type's own read.");
    }

    public override async Task<Results<Ok<SearchResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        SearchRecordsRequest req, CancellationToken ct)
    {
        var granted = await _permissions.GetPermissionsAsync(ct);
        var readable = SmartEnum<SrmModule>.List.Where(m => granted.Contains(m.ReadPermission)).ToList();

        var result = await _mediator.Send(
            new SearchRecordsQuery(
                req.Q, req.Types, req.Sort, readable, _currentUser.LocalUserId, req.PageNumber, req.PageSize,
                SearchFilterRequestMapper.ToInput(req.Filter)),
            ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(new SearchResponse(
                [.. result.Value.Page.Items.Select(SearchResponseMapper.ToResponse)],
                result.Value.Page.PageNumber,
                result.Value.Page.PageSize,
                result.Value.Page.TotalCount,
                result.Value.Page.TotalPages,
                new SearchFacetsResponse(
                    [.. result.Value.TypeFacets.Select(f => new SearchTypeFacetResponse(f.Key, f.Count))],
                    result.Value.Facets.Status is { } status
                        ? [.. status.Select(f => new SearchStatusFacetResponse(f.Key, f.DisplayName, f.Count))]
                        : null,
                    SearchResponseMapper.ToResponse(result.Value.Facets.Tags),
                    SearchResponseMapper.ToResponse(result.Value.Facets.Countries),
                    SearchResponseMapper.ToResponse(result.Value.Facets.Responsible)),
                result.Value.IgnoredTypes)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
