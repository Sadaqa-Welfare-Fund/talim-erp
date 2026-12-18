using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Me.Mappers;

/// <summary>DTO → wire mapping for the personal calendar. A straight structural copy: kinds and status names are
/// already strings.</summary>
public static class MeCalendarMappers
{
    public static MeCalendarResponse ToResponse(MeCalendarDto dto) =>
        new(dto.From, dto.To, [.. dto.Items.Select(ToResponse)]);

    private static MeCalendarItemResponse ToResponse(MeCalendarItemDto item) =>
        new(item.Kind, item.Id, item.Title, item.Date, item.DateKind, item.Status, item.IsOverdue, item.Priority,
            item.IsBlocked, item.IsPaused);
}
