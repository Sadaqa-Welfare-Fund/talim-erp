using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Tags.Queries.ListTags;

public sealed record ListTagsQuery(bool? ActiveOnly = null)
    : IRequest<Result<IReadOnlyCollection<TagDto>>>;
