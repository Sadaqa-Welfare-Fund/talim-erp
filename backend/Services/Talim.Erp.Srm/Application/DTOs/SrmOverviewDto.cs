namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>
/// Every SRM module's statistics as the application layer carries them. A null member means the module was not
/// dispatched — because the caller did not ask for it, or may not read it — and never means "none exist".
/// <para>
/// <paramref name="GeneratedAt"/> is the instant the composite read its clock and handed to every module that
/// needed one.
/// </para>
/// </summary>
public sealed record SrmOverviewDto(
    DateTimeOffset GeneratedAt,
    CampaignStatisticsDto? Campaigns,
    PartnerStatisticsDto? Partners,
    ContactStatisticsDto? Contacts,
    ProjectStatisticsDto? Projects,
    TaskStatisticsDto? Tasks,
    NoteStatisticsDto? Notes,
    DocumentStatisticsDto? Documents);
