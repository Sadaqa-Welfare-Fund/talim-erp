namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>The current user's task dashboard. <c>DueSoonCount</c> is the full count; <c>DueSoon</c> the
/// truncated list.</summary>
public sealed record MeTaskOverviewDto(
    int Open,
    int Overdue,
    int Blocked,
    int DueSoonCount,
    IReadOnlyList<MeTaskDueSoonDto> DueSoon,
    IReadOnlyList<MeTaskDueSoonDto> OverdueItems);

public sealed record MeTaskDueSoonDto(
    Guid Id,
    string Title,
    DateTimeOffset DueAt,
    string Priority,
    string Status);

/// <summary>The current user's project dashboard. <c>DueSoonCount</c> is the full count; <c>DueSoon</c> the
/// truncated list.</summary>
public sealed record MeProjectOverviewDto(
    int Total,
    int Active,
    int Delayed,
    int DueSoonCount,
    IReadOnlyList<MeProjectDueSoonDto> DueSoon);

public sealed record MeProjectDueSoonDto(
    Guid Id,
    string Title,
    DateTimeOffset EndDate,
    string Status);

/// <summary>
/// The current user's home dashboard: their task section, their project section, and their campaign section, and
/// the instant all three were computed against. Unlike <c>SrmOverviewDto</c> no member is optional — all three
/// sections always render, because the endpoint gates on <c>srm.access</c> alone and returns the caller's own
/// data.
/// </summary>
public sealed record MeOverviewDto(
    DateTimeOffset GeneratedAt,
    MeTaskOverviewDto Tasks,
    MeProjectOverviewDto Projects,
    MeCampaignOverviewDto Campaigns);

/// <summary>The current user's campaign dashboard. <c>DueSoonCount</c> is the full count; <c>DueSoon</c> the
/// truncated list.</summary>
public sealed record MeCampaignOverviewDto(
    int Total,
    int Active,
    int Delayed,
    int DueSoonCount,
    IReadOnlyList<MeCampaignDueSoonDto> DueSoon);

public sealed record MeCampaignDueSoonDto(
    Guid Id,
    string Name,
    DateTimeOffset EndDate,
    string Status);
