using Ardalis.Result;
using Mediator;

namespace Talim.Erp.Srm.Application.Features.Search.Queries.GetSearchFields;

/// <summary>
/// The filter field registry as data (spec §4.4): every <c>SearchField</c> and the statuses per type. It takes no
/// input and its answer is identical for every caller — field metadata leaks nothing; the frontend intersects the
/// types with what the caller may read.
/// </summary>
public sealed record GetSearchFieldsQuery : IRequest<Result<SearchFieldsResult>>;
