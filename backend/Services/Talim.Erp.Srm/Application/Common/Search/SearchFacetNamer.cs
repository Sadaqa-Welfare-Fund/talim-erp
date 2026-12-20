using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Common.Search;

/// <inheritdoc cref="ISearchFacetNamer"/>
public sealed class SearchFacetNamer(
    ITagRepository tags,
    ICountryRepository countries,
    IUserDisplayNameDirectory userNames) : ISearchFacetNamer
{
    private readonly ITagRepository _tags = tags;
    private readonly ICountryRepository _countries = countries;
    private readonly IUserDisplayNameDirectory _userNames = userNames;

    public async Task<SearchFieldFacetsDto> NameAsync(
        SearchFacetCounts counts, SrmModule? statusType, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(counts);

        // Catalogue rows are read regardless of IsActive: a record carrying a retired tag still reads its name.
        IReadOnlyDictionary<Guid, string> tagNames = counts.Tags.Count == 0
            ? new Dictionary<Guid, string>()
            : (await _tags.ListByIdsAsync(counts.Tags.Select(b => b.Id), cancellationToken))
                .ToDictionary(t => t.Id, t => t.Name);
        IReadOnlyDictionary<Guid, string> countryNames = counts.Countries.Count == 0
            ? new Dictionary<Guid, string>()
            : (await _countries.ListByIdsAsync(counts.Countries.Select(b => b.Id), cancellationToken))
                .ToDictionary(c => c.Id, c => c.Name);
        var userNames = counts.Responsible.Count == 0
            ? new Dictionary<Guid, string>()
            : await _userNames.GetDisplayNamesAsync(counts.Responsible.Select(b => b.Id), cancellationToken);

        IReadOnlyList<SearchStatusFacetDto>? status = counts.Statuses is null || statusType is null
            ? null
            :
            [
                .. counts.Statuses.Select(b => new SearchStatusFacetDto(
                    b.Key, SearchStatusCatalog.DisplayName(statusType, b.Key) ?? b.Key, b.Count)),
            ];

        return new SearchFieldFacetsDto(
            status, Labelled(counts.Tags, tagNames), Labelled(counts.Countries, countryNames),
            Labelled(counts.Responsible, userNames));
    }

    /// <summary>The buckets in their order, each named from <paramref name="names"/> or by its id (house
    /// convention for an unresolvable reference).</summary>
    private static IReadOnlyList<SearchRefFacetDto> Labelled(
        IReadOnlyList<SearchIdCount> buckets, IReadOnlyDictionary<Guid, string> names) =>
        [.. buckets.Select(b => new SearchRefFacetDto(b.Id, names.GetValueOrDefault(b.Id) ?? b.Id.ToString(), b.Count))];
}
