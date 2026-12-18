using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.PartnerTypes.Queries.GetPartnerType;

public sealed record GetPartnerTypeQuery(Guid Id) : IRequest<Result<PartnerTypeDto>>;
