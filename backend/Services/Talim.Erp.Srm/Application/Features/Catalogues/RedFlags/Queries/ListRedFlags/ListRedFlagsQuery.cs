using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.RedFlags.Queries.ListRedFlags;

public sealed record ListRedFlagsQuery(bool? ActiveOnly = null)
    : IRequest<Result<IReadOnlyCollection<RedFlagDto>>>;
