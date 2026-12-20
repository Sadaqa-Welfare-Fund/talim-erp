using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Api.Endpoints.Search;

/// <summary>Maps search hits and facet buckets onto the wire contract; shared by the search endpoints.</summary>
internal static class SearchResponseMapper
{
    public static SearchHitResponse ToResponse(SearchHitDto hit) => new(
        hit.EntityType,
        hit.EntityId,
        hit.Title,
        hit.Code,
        hit.Excerpt,
        hit.Status,
        hit.StatusDisplayName,
        hit.Parent is { } parent ? new SearchParentResponse(parent.EntityType, parent.EntityId, parent.Name) : null,
        hit.Responsible is { } user ? new UserRefResponse(user.Id, user.Name) : null,
        hit.UpdatedOnUtc);

    /// <summary>A labelled facet's buckets, in order.</summary>
    public static IReadOnlyList<SearchRefFacetResponse> ToResponse(IReadOnlyList<SearchRefFacetDto> buckets) =>
        [.. buckets.Select(b => new SearchRefFacetResponse(b.Id, b.Name, b.Count))];
}
