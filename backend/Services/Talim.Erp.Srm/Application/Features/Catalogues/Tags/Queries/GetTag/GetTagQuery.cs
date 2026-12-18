using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Tags.Queries.GetTag;

public sealed record GetTagQuery(Guid Id) : IRequest<Result<TagDto>>;
