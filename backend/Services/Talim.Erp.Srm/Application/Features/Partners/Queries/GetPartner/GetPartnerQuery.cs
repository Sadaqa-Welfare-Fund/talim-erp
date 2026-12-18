using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Partners.Queries.GetPartner;

public sealed record GetPartnerQuery(Guid Id) : IRequest<Result<PartnerDto>>;
