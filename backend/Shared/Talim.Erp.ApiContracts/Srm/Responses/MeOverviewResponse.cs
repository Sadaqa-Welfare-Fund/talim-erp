namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>
/// The current user's home dashboard. All three sections always present (the endpoint gates on <c>srm.access</c>
/// and returns the caller's own data); <c>generatedAt</c> is the instant all three were counted against, and the
/// instant the due-soon windows were measured from.
/// </summary>
public sealed record MeOverviewResponse(
    DateTimeOffset GeneratedAt,
    MeTaskOverviewResponse Tasks,
    MeProjectOverviewResponse Projects,
    MeCampaignOverviewResponse Campaigns);

public sealed record MeTaskOverviewResponse(
    int Open,
    int Overdue,
    int Blocked,
    int DueSoonCount,
    IReadOnlyList<MeTaskDueSoonResponse> DueSoon,
    IReadOnlyList<MeTaskDueSoonResponse> OverdueItems);

public sealed record MeTaskDueSoonResponse(
    Guid Id,
    string Title,
    DateTimeOffset DueAt,
    string Priority,
    string Status);

public sealed record MeProjectOverviewResponse(
    int Total,
    int Active,
    int Delayed,
    int DueSoonCount,
    IReadOnlyList<MeProjectDueSoonResponse> DueSoon);

public sealed record MeProjectDueSoonResponse(
    Guid Id,
    string Title,
    DateTimeOffset EndDate,
    string Status);

public sealed record MeCampaignOverviewResponse(
    int Total,
    int Active,
    int Delayed,
    int DueSoonCount,
    IReadOnlyList<MeCampaignDueSoonResponse> DueSoon);

public sealed record MeCampaignDueSoonResponse(
    Guid Id,
    string Name,
    DateTimeOffset EndDate,
    string Status);
