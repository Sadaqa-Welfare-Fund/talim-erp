using Ardalis.Result;
using Ardalis.SmartEnum;
using Mediator;
using Talim.Erp.SharedKernel.Catalogues;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Domain.Projects.Enums;

namespace Talim.Erp.Srm.Application.Features.Projects.Queries.GetProjectStatistics;

public sealed class GetProjectStatisticsQueryHandler(
    IProjectRepository repository,
    IProjectTypeRepository projectTypes,
    ICountryRepository countries,
    TimeProvider timeProvider)
    : IRequestHandler<GetProjectStatisticsQuery, Result<ProjectStatisticsDto>>
{
    private readonly IProjectRepository _repository = repository;
    private readonly IProjectTypeRepository _projectTypes = projectTypes;
    private readonly ICountryRepository _countries = countries;
    private readonly TimeProvider _timeProvider = timeProvider;

    public async ValueTask<Result<ProjectStatisticsDto>> Handle(
        GetProjectStatisticsQuery request, CancellationToken cancellationToken)
    {
        // The composer's instant when there is one, this module's own clock otherwise. The overview reads the
        // clock once so that its two clock-dependent members are counted against the same moment as each other
        // and as the instant it publishes; a caller of this endpoint supplies nothing, so the module chooses.
        // Either way the instant is read once and passed down — the clock is a decision about the response, not
        // something infrastructure should reach for.
        var nowUtc = request.AsOf ?? _timeProvider.GetUtcNow();

        var counts = await _repository.GetStatisticsAsync(nowUtc, cancellationToken);

        // One lookup per catalogue for the whole response, over the ids actually in use. Each repository
        // short-circuits an empty id set, so an axis with no values costs no query.
        var typeNames = (await _projectTypes.ListByIdsAsync(counts.ByType.Keys, cancellationToken))
            .ToDictionary(row => row.Id, row => row.Name);
        var countryNames = (await _countries.ListByIdsAsync(counts.ByCountry.Keys, cancellationToken))
            .ToDictionary(row => row.Id, row => row.Name);

        return Result<ProjectStatisticsDto>.Success(new ProjectStatisticsDto(
            nowUtc,
            counts.Total,
            counts.Paused,
            counts.Delayed,
            counts.Beneficiaries,
            counts.TargetQuantity,
            Closed(SmartEnum<ProjectStatus>.List, counts.ByStatus),
            Closed(SmartEnum<ProjectPriority>.List, counts.ByPriority),
            Open(counts.ByType, typeNames),
            Open(counts.ByCountry, countryNames)));
    }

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
