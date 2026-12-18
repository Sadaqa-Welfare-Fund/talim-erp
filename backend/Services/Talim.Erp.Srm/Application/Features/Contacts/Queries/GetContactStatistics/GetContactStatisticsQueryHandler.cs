using Ardalis.Result;
using Ardalis.SmartEnum;
using Mediator;
using Talim.Erp.SharedKernel.Catalogues;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Contacts.Enums;

namespace Talim.Erp.Srm.Application.Features.Contacts.Queries.GetContactStatistics;

public sealed class GetContactStatisticsQueryHandler(
    IContactRepository repository,
    ICountryRepository countries,
    ILanguageRepository languages)
    : IRequestHandler<GetContactStatisticsQuery, Result<ContactStatisticsDto>>
{
    private readonly IContactRepository _repository = repository;
    private readonly ICountryRepository _countries = countries;
    private readonly ILanguageRepository _languages = languages;

    public async ValueTask<Result<ContactStatisticsDto>> Handle(
        GetContactStatisticsQuery request, CancellationToken cancellationToken)
    {
        var counts = await _repository.GetStatisticsAsync(cancellationToken);

        // One lookup per catalogue for the whole response, over the ids actually in use. Each repository
        // short-circuits an empty id set, so an axis with no values costs no query.
        var countryNames = (await _countries.ListByIdsAsync(counts.ByCountry.Keys, cancellationToken))
            .ToDictionary(row => row.Id, row => row.Name);
        var languageNames = (await _languages.ListByIdsAsync(counts.WithLanguage.Keys, cancellationToken))
            .ToDictionary(row => row.Id, row => row.Name);

        return Result<ContactStatisticsDto>.Success(new ContactStatisticsDto(
            counts.Total,
            counts.Active,
            counts.LinkedToPartner,
            counts.PrimaryForPartner,
            counts.WhatsappReachable,
            counts.EmergencyContactOnFile,
            WithUnspecifiedLast(Closed(SmartEnum<ContactType>.List, counts.ByContactType), counts.ContactTypeUnspecified),
            WithUnspecifiedLast(Closed(SmartEnum<ContactChannel>.List, counts.ByPreferredChannel), counts.PreferredChannelUnspecified),
            WithUnspecifiedFirst(Open(counts.ByCountry, countryNames), counts.CountryUnspecified),
            Open(counts.WithLanguage, languageNames)));
    }

    /// <summary>The id and name of the synthetic bucket. NOT a SmartEnum member — nothing may set a contact's
    /// type or channel to "Unspecified"; the value is the absence of a value.</summary>
    private const string UnspecifiedId = "Unspecified";

    /// <summary>Closed axis: members in member order, then the absences. Appended rather than seeded into the
    /// member list because the bucket is not a member and must not shift the enum's own order.</summary>
    private static IReadOnlyList<StatisticCountDto> WithUnspecifiedLast(
        IReadOnlyList<StatisticCountDto> members, int unspecified) =>
        [.. members, new StatisticCountDto(UnspecifiedId, UnspecifiedId, unspecified)];

    /// <summary>Open axis: the absences FIRST when there are any, ahead of the count ordering — not appended,
    /// unconditionally, the way the closed axes do it. Resist making the three axes symmetric: a closed axis's
    /// whole contract is publishing every member including the zeros, so its bucket belongs there even at zero.
    /// An open axis's contract is the opposite — it publishes only values actually in use, so a zero
    /// <paramref name="unspecified"/> means no contact lacks the value and the bucket is omitted entirely. A
    /// fresh environment must answer <c>byCountry: []</c>, not a list with one empty bucket in it — a client
    /// gating a chart on <c>if (list.length)</c> would otherwise draw a chart of nothing. When the bucket IS
    /// present it still goes first, ahead of the count ordering, for the same reason as ever: a client capping
    /// an open axis discards the tail, and appending would make "how many are incomplete" the first number to
    /// disappear.</summary>
    private static IReadOnlyList<StatisticCountDto> WithUnspecifiedFirst(
        IReadOnlyList<StatisticCountDto> ordered, int unspecified) =>
        unspecified == 0 ? ordered : [new StatisticCountDto(UnspecifiedId, UnspecifiedId, unspecified), .. ordered];

    /// <summary>
    /// A closed axis: every member, in member order, with the ones the database had no rows for filled in at
    /// zero, so a client renders a stable set of chips without knowing the member list.
    /// </summary>
    private static IReadOnlyList<StatisticCountDto> Closed<TEnum>(
        IReadOnlyCollection<TEnum> members, IReadOnlyDictionary<TEnum, int> counts)
        where TEnum : SmartEnum<TEnum>, ICatalogue =>
        [.. members
            .OrderBy(member => member.Value)
            .Select(member => new StatisticCountDto(
                member.Id, member.DisplayName, counts.TryGetValue(member, out var count) ? count : 0))];

    /// <summary>
    /// An open axis: only the values in use, largest first, ties broken by name so the order is total and does
    /// not reshuffle between requests. A value whose catalogue row cannot be named falls back to its id rather
    /// than being dropped — the count is real, and dropping it would silently change what the numbers add up to.
    /// </summary>
    private static IReadOnlyList<StatisticCountDto> Open(
        IReadOnlyDictionary<Guid, int> counts, IReadOnlyDictionary<Guid, string> names) =>
        [.. counts
            .Select(entry => new StatisticCountDto(
                entry.Key.ToString(),
                names.TryGetValue(entry.Key, out var name) ? name : entry.Key.ToString(),
                entry.Value))
            .OrderByDescending(item => item.Count)
            .ThenBy(item => item.Name, StringComparer.Ordinal)];
}
