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
using Talim.Erp.Srm.Application.Features.Search.Queries.QuickSearch;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Search;

/// <summary>
/// The palette's search: the top <c>perType</c> hits of every readable type, plus a count per type.
/// <para>
/// Opens on <c>srm.access</c>; the readable types are resolved here, as the overview does. <c>q</c> travels in the
/// query string and may reach access logs — accepted (spec §3.1): the palette is the only consumer and the logs
/// are internal.
/// </para>
/// </summary>
public sealed class QuickSearchEndpoint(IMediator mediator, ICurrentUserPermissions permissions)
    : EndpointWithoutRequest<Results<Ok<QuickSearchResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;
    private readonly ICurrentUserPermissions _permissions = permissions;

    public override void Configure()
    {
        Get(SearchApiRoutes.Quick);

        Policies(PermissionPolicy.For(SrmPermissions.Access));
        Tags("Search");
        Summary(s => s.Summary =
            "Quick search for the command palette: the top perType (1..10, default 5) hits per readable type by "
            + "relevance, with each type's hit count. q is required (max 200 characters, max 8 words) and must "
            + "contain a word of at least 2 letters or digits. types (optional, comma-separated or repeated, "
            + "case-insensitive) narrows the search: an unknown type is a 400, a type the caller cannot read is "
            + "dropped. Groups are ordered by their best hit; empty groups are omitted. A perType that is not an integer falls back to 5. Requires srm.access plus each "
            + "type's own read.");
    }

    public override async Task<Results<Ok<QuickSearchResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        var granted = await _permissions.GetPermissionsAsync(ct);
        var readable = SmartEnum<SrmModule>.List.Where(m => granted.Contains(m.ReadPermission)).ToList();

        var result = await _mediator.Send(
            new QuickSearchQuery(
                Query<string?>("q", isRequired: false),
                Query<int?>("perType", isRequired: false) ?? QuickSearchQuery.DefaultPerType,
                readable,
                RequestedTypes()),
            ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(new QuickSearchResponse(
                [.. result.Value.Groups.Select(g => new QuickSearchGroupResponse(
                    g.EntityType, g.Count, [.. g.Items.Select(SearchResponseMapper.ToResponse)]))],
                result.Value.Total)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }

    /// <summary><c>types</c> as comma-separated and/or repeated values, trimmed, blanks dropped; null when none is
    /// named (every readable type).</summary>
    private IReadOnlyList<string>? RequestedTypes()
    {
        var names = HttpContext.Request.Query["types"]
            .SelectMany(value => (value ?? string.Empty).Split(
                ',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            .ToList();

        return names.Count == 0 ? null : names;
    }
}
