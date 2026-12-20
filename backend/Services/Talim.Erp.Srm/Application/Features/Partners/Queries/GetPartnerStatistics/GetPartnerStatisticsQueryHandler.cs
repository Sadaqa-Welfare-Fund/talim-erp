using Ardalis.Result;
using Ardalis.SmartEnum;
using Mediator;
using Talim.Erp.SharedKernel.Catalogues;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Partners.Enums;

namespace Talim.Erp.Srm.Application.Features.Partners.Queries.GetPartnerStatistics;

public sealed class GetPartnerStatisticsQueryHandler(
    IPartnerRepository repository,
    IPartnerTypeRepository partnerTypes,
    IRedFlagRepository redFlags,
    ICountryRepository countries)
    : IRequestHandler<GetPartnerStatisticsQuery, Result<PartnerStatisticsDto>>
{
    private readonly IPartnerRepository _repository = repository;
    private readonly IPartnerTypeRepository _partnerTypes = partnerTypes;
    private readonly IRedFlagRepository _redFlags = redFlags;
    private readonly ICountryRepository _countries = countries;

    public async ValueTask<Result<PartnerStatisticsDto>> Handle(
        GetPartnerStatisticsQuery request, CancellationToken cancellationToken)
    {
        var counts = await _repository.GetStatisticsAsync(cancellationToken);

        // One lookup per catalogue for the whole response, over the ids actually in use — the same shape the
        // list's name resolution uses, and the reason the repository returns ids rather than names. Each
        // repository short-circuits an empty id set, so an axis with no values costs no query.
        var typeNames = (await _partnerTypes.ListByIdsAsync(counts.ByType.Keys, cancellationToken))
            .ToDictionary(row => row.Id, row => row.Name);
        var redFlagNames = (await _redFlags.ListByIdsAsync(counts.WithRedFlag.Keys, cancellationToken))
            .ToDictionary(row => row.Id, row => row.Name);
        var countryNames = (await _countries.ListByIdsAsync(counts.WithOperatingCountry.Keys, cancellationToken))
            .ToDictionary(row => row.Id, row => row.Name);

        return Result<PartnerStatisticsDto>.Success(new PartnerStatisticsDto(
            counts.Total,
            counts.Flagged,
            counts.MouSigned,
            counts.ApprovedForNewProjects,
            Closed(SmartEnum<PartnerStatus>.List, counts.ByStatus),
            Closed(SmartEnum<RiskLevel>.List, counts.ByRiskLevel),
            Closed(SmartEnum<DueDiligenceStatus>.List, counts.ByDueDiligenceStatus),
            Open(counts.ByType, typeNames),
            Open(counts.WithRedFlag, redFlagNames),
            Open(counts.WithOperatingCountry, countryNames)));
    }

    /// <summary>
    /// A closed axis: every member, in member order, with the ones the database had no rows for filled in at
    /// zero. A client renders a fixed set of chips from this without knowing the member list — which is what it
    /// asked the server for.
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
    /// not reshuffle between requests. Padding this with zeros would put a whole catalogue in every payload.
    /// <para>
    /// A value whose catalogue row cannot be named falls back to its id rather than being dropped: the count is
    /// real, and dropping it would silently change what the numbers add up to.
    /// </para>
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
