using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Catalogues.PartnerTypes.Queries.ListPartnerTypes;

public sealed record ListPartnerTypesQuery(bool? ActiveOnly = null)
    : IRequest<Result<IReadOnlyCollection<PartnerTypeDto>>>;
