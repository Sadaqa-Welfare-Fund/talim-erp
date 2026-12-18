using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.RedFlags.Queries.GetRedFlag;

public sealed record GetRedFlagQuery(Guid Id) : IRequest<Result<RedFlagDto>>;
