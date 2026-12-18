using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Search.Queries.GetSearchFields;

/// <summary>The filter fields in registry order, and the statuses of every type that has them.</summary>
public sealed record SearchFieldsResult(
    IReadOnlyList<SearchFieldDescriptorDto> Fields,
    IReadOnlyList<SearchTypeStatusesDto> Statuses);
