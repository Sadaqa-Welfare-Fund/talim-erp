using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Catalogues.Currencies.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Currencies.Mappers;

internal static class CurrencyMappers
{
    public static CurrencyDto ToDto(Currency currency) => new(
        currency.Id,
        currency.Code,
        currency.Name,
        currency.IsActive,
        currency.CreatedOnUtc,
        currency.CreatedBy,
        currency.LastModifiedOnUtc,
        currency.LastModifiedBy);

    public static CurrencyResponse ToResponse(CurrencyDto dto) => new(
        dto.Id,
        dto.Code,
        dto.Name,
        dto.IsActive,
        dto.CreatedOnUtc,
        dto.CreatedBy,
        dto.LastModifiedOnUtc,
        dto.LastModifiedBy);
}
