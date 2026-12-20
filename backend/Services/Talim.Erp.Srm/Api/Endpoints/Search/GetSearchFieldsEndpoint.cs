using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Search.Queries.GetSearchFields;
using Talim.Erp.Srm.Infrastructure.Authorization;
using Talim.Erp.Web;

namespace Talim.Erp.Srm.Api.Endpoints.Search;

/// <summary>
/// The filter field registry as data (spec §4.4), so the frontend builds its "Add filter" menu and the "reads as"
/// sentence without duplicating the table. Static and identical for every caller; gated on <c>srm.access</c> only —
/// field metadata leaks nothing and the frontend intersects the types with what the caller may read.
/// </summary>
public sealed class GetSearchFieldsEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<SearchFieldsResponse>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(SearchApiRoutes.Fields);

        Policies(PermissionPolicy.For(SrmPermissions.Access));
        Tags("Search");
        Summary(s => s.Summary =
            "The search filter fields: for each field its name, operators, applicable types, value source (status, "
            + "enum values, catalogue key(s) under /api/srm/catalogues, user with me, entity type, boolean, date) and "
            + "whether it matches anything under the given record (isAncestry); plus the statuses per type with "
            + "display names. Static and identical for every caller. Requires srm.access.");
    }

    public override async Task<Results<Ok<SearchFieldsResponse>, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        var result = await _mediator.Send(new GetSearchFieldsQuery(), ct);
        return result.Status == ResultStatus.Ok
            ? TypedResults.Ok(ToResponse(result.Value))
            : result.ToProblem();
    }

    private static SearchFieldsResponse ToResponse(SearchFieldsResult fields) => new(
        [
            .. fields.Fields.Select(f => new SearchFieldResponse(
                f.Name,
                f.Operators,
                f.ApplicableTypes,
                new SearchValueSourceResponse(
                    f.ValueSource.Kind,
                    f.ValueSource.Catalogue,
                    f.ValueSource.Catalogues is { } catalogues
                        ? [.. catalogues.Select(c => new SearchTypeCatalogueResponse(c.EntityType, c.Catalogue))]
                        : null,
                    f.ValueSource.EntityType,
                    f.ValueSource.Values is { } values ? ToResponse(values) : null,
                    f.ValueSource.AllowsMe),
                f.IsAncestry)),
        ],
        [.. fields.Statuses.Select(s => new SearchTypeStatusesResponse(s.EntityType, ToResponse(s.Statuses)))]);

    private static IReadOnlyList<SearchEnumValueResponse> ToResponse(IReadOnlyList<SearchEnumValueDto> values) =>
        [.. values.Select(v => new SearchEnumValueResponse(v.Key, v.DisplayName))];
}
