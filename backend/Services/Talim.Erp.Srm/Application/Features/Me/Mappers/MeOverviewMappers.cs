using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Me.Mappers;

/// <summary>DTO → wire mapping for the personal dashboard. A straight structural copy — the DTOs already carry
/// the SmartEnum names as strings, so nothing is resolved here.</summary>
public static class MeOverviewMappers
{
    public static MeOverviewResponse ToResponse(MeOverviewDto dto) =>
        new(dto.GeneratedAt, ToResponse(dto.Tasks), ToResponse(dto.Projects), ToResponse(dto.Campaigns));

    private static MeTaskOverviewResponse ToResponse(MeTaskOverviewDto dto) =>
        new(dto.Open, dto.Overdue, dto.Blocked, dto.DueSoonCount,
            [.. dto.DueSoon.Select(r => new MeTaskDueSoonResponse(r.Id, r.Title, r.DueAt, r.Priority, r.Status))],
            [.. dto.OverdueItems.Select(r => new MeTaskDueSoonResponse(r.Id, r.Title, r.DueAt, r.Priority, r.Status))]);

    private static MeProjectOverviewResponse ToResponse(MeProjectOverviewDto dto) =>
        new(dto.Total, dto.Active, dto.Delayed, dto.DueSoonCount,
            [.. dto.DueSoon.Select(r => new MeProjectDueSoonResponse(r.Id, r.Title, r.EndDate, r.Status))]);

    private static MeCampaignOverviewResponse ToResponse(MeCampaignOverviewDto dto) =>
        new(dto.Total, dto.Active, dto.Delayed, dto.DueSoonCount,
            [.. dto.DueSoon.Select(r => new MeCampaignDueSoonResponse(r.Id, r.Name, r.EndDate, r.Status))]);
}
