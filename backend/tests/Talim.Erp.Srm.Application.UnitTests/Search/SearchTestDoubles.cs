using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Search;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;

namespace Talim.Erp.Srm.Application.UnitTests.Search;

internal static class SearchRows
{
    public static readonly DateTimeOffset Updated = new(2026, 11, 30, 10, 12, 0, TimeSpan.Zero);

    public static SearchRow Row(
        SrmModule type,
        Guid? id = null,
        string title = "Title",
        string? code = null,
        string? body = null,
        string? status = null,
        Guid? responsible = null,
        Guid? partner = null,
        Guid? campaign = null,
        Guid? project = null,
        Guid? contact = null,
        Guid? task = null) =>
        new(type, id ?? Guid.NewGuid(), title, code, body, status, responsible,
            partner, campaign, project, contact, task, Updated);
}

/// <summary>A hand-rolled read side: normalisation is lower + trim (Postgres does it for real), the canned page and
/// groups are returned as given, and every call is recorded so a test can assert what was asked.</summary>
internal sealed class FakeSearchReadRepository : ISearchReadRepository
{
    public SearchPage Page { get; set; } = new([], new Dictionary<SrmModule, int>());

    public IReadOnlyList<SearchQuickGroup> Groups { get; set; } = [];

    public SearchAncestors Ancestors { get; set; } = SearchAncestors.Empty;

    public List<string> Normalized { get; } = [];

    public SearchCriteria? LastCriteria { get; private set; }

    public (int PageNumber, int PageSize)? LastPaging { get; private set; }

    public int? LastPerType { get; private set; }

    public int SearchCalls { get; private set; }

    public int QuickCalls { get; private set; }

    public SearchFacetCounts Facets { get; set; } = SearchFacetCounts.Empty;

    public int FacetCalls { get; private set; }

    public int? LastFacetTop { get; private set; }

    public SearchCriteria? LastFacetCriteria { get; private set; }

    public Task<string?> NormalizeAsync(string text, CancellationToken ct)
    {
        Normalized.Add(text);
        var value = text.Trim().ToLowerInvariant();
        return Task.FromResult<string?>(value.Length == 0 ? null : value);
    }

    public Task<SearchPage> SearchAsync(SearchCriteria criteria, int pageNumber, int pageSize, CancellationToken ct)
    {
        SearchCalls++;
        LastCriteria = criteria;
        LastPaging = (pageNumber, pageSize);
        return Task.FromResult(Page);
    }

    public Task<SearchFacetCounts> FacetsAsync(SearchCriteria criteria, int top, CancellationToken ct)
    {
        FacetCalls++;
        LastFacetCriteria = criteria;
        LastFacetTop = top;
        return Task.FromResult(Facets);
    }

    public Task<IReadOnlyList<SearchQuickGroup>> QuickAsync(SearchCriteria criteria, int perType, CancellationToken ct)
    {
        QuickCalls++;
        LastCriteria = criteria;
        LastPerType = perType;
        return Task.FromResult(Groups);
    }

    public Task<SearchAncestors> GetAncestorsAsync(IReadOnlyCollection<SearchRow> rows, CancellationToken ct) =>
        Task.FromResult(Ancestors);
}

/// <summary>Names entities from a fixed map and records every reference it was asked for.</summary>
internal sealed class FakeEntityNames(Dictionary<InteractionEntityReference, string>? names = null)
    : IInteractionEntityNameResolver
{
    private readonly Dictionary<InteractionEntityReference, string> _names = names ?? [];

    public List<InteractionEntityReference> Asked { get; } = [];

    public Task<InteractionEntityNames> ResolveAsync(
        IEnumerable<InteractionEntityReference> references, CancellationToken cancellationToken)
    {
        var list = references.ToList();
        Asked.AddRange(list);
        return Task.FromResult(InteractionEntityNames.From(
            _names.Where(pair => list.Contains(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value)));
    }
}

/// <summary>Names users from a fixed map (absent = unknown user), recording each batch.</summary>
internal sealed class FakeUserNames(Dictionary<Guid, string>? names = null) : IUserDisplayNameDirectory
{
    private readonly Dictionary<Guid, string> _names = names ?? [];

    public List<IReadOnlyList<Guid>> Batches { get; } = [];

    public Task<IReadOnlyDictionary<Guid, string>> GetDisplayNamesAsync(
        IEnumerable<Guid> localUserIds, CancellationToken cancellationToken = default)
    {
        var ids = localUserIds.ToList();
        Batches.Add(ids);
        IReadOnlyDictionary<Guid, string> found = ids.Distinct()
            .Where(_names.ContainsKey)
            .ToDictionary(id => id, id => _names[id]);
        return Task.FromResult(found);
    }
}

/// <summary>A <see cref="SearchFacetNamer"/> over mocked tag and country repositories that know the given rows; the
/// mocks are exposed so a test can assert how often each was asked.</summary>
internal sealed class FacetNames
{
    public FacetNames(
        IEnumerable<Tag>? tags = null, IEnumerable<Country>? countries = null, FakeUserNames? users = null)
    {
        var knownTags = tags?.ToList() ?? [];
        var knownCountries = countries?.ToList() ?? [];
        Users = users ?? new FakeUserNames();

        Tags
            .Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<Guid> ids, CancellationToken _) =>
                (IReadOnlyList<Tag>)knownTags.Where(t => ids.Contains(t.Id)).ToList());
        Countries
            .Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<Guid> ids, CancellationToken _) =>
                (IReadOnlyList<Country>)knownCountries.Where(c => ids.Contains(c.Id)).ToList());

        Namer = new SearchFacetNamer(Tags.Object, Countries.Object, Users);
    }

    public Mock<ITagRepository> Tags { get; } = new();

    public Mock<ICountryRepository> Countries { get; } = new();

    public FakeUserNames Users { get; }

    public SearchFacetNamer Namer { get; }
}
