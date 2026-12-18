namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>
/// The contact counts as the application layer carries them: the whole directory described, every axis already
/// seeded, ordered and named.
/// <para>
/// There is no status member and none is missing — a contact's activity is the boolean carried by
/// <paramref name="Active"/>. The <c>By…</c> members are partitions and sum to <paramref name="Total"/>;
/// <paramref name="WithLanguage"/> is a tally and does not.
/// </para>
/// </summary>
public sealed record ContactStatisticsDto(
    int Total,
    int Active,
    int LinkedToPartner,
    int PrimaryForPartner,
    int WhatsappReachable,
    int EmergencyContactOnFile,
    IReadOnlyList<StatisticCountDto> ByContactType,
    IReadOnlyList<StatisticCountDto> ByPreferredChannel,
    IReadOnlyList<StatisticCountDto> ByCountry,
    IReadOnlyList<StatisticCountDto> WithLanguage);
