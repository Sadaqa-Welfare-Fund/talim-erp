using Ardalis.Result;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Search;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Search.Queries.SearchRecords;
using static Talim.Erp.Srm.Application.UnitTests.Search.SearchRows;

namespace Talim.Erp.Srm.Application.UnitTests.Search;

/// <summary>
/// The page handler over a fake read side: what criteria it builds (tokens, sort, selection), what it refuses
/// (too many tokens), and how it assembles the page (total, facets, ignored types, parents, responsible).
/// </summary>
public class SearchRecordsQueryHandlerTests
{
    private static readonly SrmModule[] All = [.. Ardalis.SmartEnum.SmartEnum<SrmModule>.List];

    private readonly FakeSearchReadRepository _repository = new();
    private readonly FakeEntityNames _entityNames;
    private readonly FakeUserNames _userNames;
    private FacetNames _facetNames = new();

    private static readonly Guid PartnerId = Guid.NewGuid();
    private static readonly Guid CampaignId = Guid.NewGuid();
    private static readonly Guid UserId = Guid.NewGuid();

    public SearchRecordsQueryHandlerTests()
    {
        _entityNames = new FakeEntityNames(new()
        {
            [new InteractionEntityReference(SrmModule.Partners, PartnerId)] = "Clean Water Initiative Kenya",
            [new InteractionEntityReference(SrmModule.Campaigns, CampaignId)] = "Water 2026",
        });
        _userNames = new FakeUserNames(new() { [UserId] = "Amina Yusuf" });
    }

    private static readonly DateTimeOffset Now = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

    private SearchRecordsQueryHandler Handler() =>
        new(_repository, new SearchHitNamer(_repository, _entityNames, _userNames), _facetNames.Namer,
            new FakeTimeProvider(Now));

    private Task<Result<SearchRecordsResult>> Send(
        string? q = "water",
        IReadOnlyList<string>? types = null,
        string? sort = null,
        IReadOnlyCollection<SrmModule>? readable = null,
        int pageNumber = 1,
        int pageSize = 20) =>
        Handler().Handle(
            new SearchRecordsQuery(q, types, sort, readable ?? All, null, pageNumber, pageSize),
            CancellationToken.None).AsTask();

    private static Dictionary<SrmModule, int> Counts(params (SrmModule Type, int Count)[] counts) =>
        counts.ToDictionary(c => c.Type, c => c.Count);

    [Fact]
    public async Task The_criteria_carry_the_local_user_and_one_clock_reading()
    {
        var me = Guid.NewGuid();

        await Handler().Handle(
            new SearchRecordsQuery("water", null, null, All, me, 1, 20), CancellationToken.None);

        Assert.Equal(me, _repository.LastCriteria!.LocalUserId);
        Assert.Equal(Now, _repository.LastCriteria.NowUtc);
    }

    [Fact]
    public async Task Nine_tokens_after_normalisation_are_refused_on_q_without_searching()
    {
        var result = await Send(q: "a1 b2 c3 d4 e5 f6 g7 h8 i9");

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == nameof(SearchRecordsQuery.Q));
        Assert.Equal(0, _repository.SearchCalls);
    }

    [Fact]
    public async Task Eight_tokens_are_accepted_and_punctuation_does_not_count()
    {
        var result = await Send(q: "a1 b2 c3 d4 e5 f6 g7 h8 -- ..");

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal(8, _repository.LastCriteria!.Tokens.Count);
    }

    [Fact]
    public async Task The_query_is_normalised_and_tokenised_into_the_criteria()
    {
        await Send(q: "  Water KE  ");

        var criteria = _repository.LastCriteria!;
        Assert.Equal("water ke", criteria.NormalizedQuery);
        Assert.Equal([new SearchToken("water", false), new SearchToken("ke", true)], criteria.Tokens);
        Assert.Equal(SearchSort.Relevance, criteria.Sort);
        Assert.Null(criteria.SelectedTypes);
        Assert.Equal(All, criteria.ReadableTypes);
        Assert.Equal((1, 20), _repository.LastPaging);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("--")]
    public async Task A_query_without_usable_tokens_is_browse_mode_sorted_by_update(string? q)
    {
        await Send(q: q);

        var criteria = _repository.LastCriteria!;
        Assert.Empty(criteria.Tokens);
        Assert.Null(criteria.NormalizedQuery);
        Assert.Equal(SearchSort.Updated, criteria.Sort);
    }

    [Theory]
    [InlineData("updated", SearchSort.Updated)]
    [InlineData("Relevance", SearchSort.Relevance)]
    public async Task An_explicit_sort_is_honoured(string sort, SearchSort expected)
    {
        await Send(sort: sort);

        Assert.Equal(expected, _repository.LastCriteria!.Sort);
    }

    [Fact]
    public async Task Requested_types_resolve_case_insensitively_without_duplicates()
    {
        var result = await Send(types: ["projects", "Partners", "PROJECTS"]);

        Assert.Equal([SrmModule.Projects, SrmModule.Partners], _repository.LastCriteria!.SelectedTypes!);
        Assert.Empty(result.Value.IgnoredTypes);
    }

    [Fact]
    public async Task A_requested_type_the_caller_cannot_read_is_dropped_and_reported()
    {
        var result = await Send(
            types: ["Partners", "notes"],
            readable: [SrmModule.Partners, SrmModule.Projects]);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal([SrmModule.Partners], _repository.LastCriteria!.SelectedTypes!);
        Assert.Equal(["Notes"], result.Value.IgnoredTypes);
    }

    [Fact]
    public async Task When_every_requested_type_is_unreadable_nothing_is_selected_but_facets_remain()
    {
        _repository.Page = new SearchPage([], Counts((SrmModule.Partners, 3)));

        var result = await Send(types: ["Notes"], readable: [SrmModule.Partners]);

        Assert.NotNull(_repository.LastCriteria!.SelectedTypes);
        Assert.Empty(_repository.LastCriteria.SelectedTypes);
        Assert.Equal(["Notes"], result.Value.IgnoredTypes);
        Assert.Equal(0, result.Value.Page.TotalCount);
        var facet = Assert.Single(result.Value.TypeFacets);
        Assert.Equal(("Partners", 3), (facet.Key, facet.Count));
    }

    [Fact]
    public async Task An_unknown_type_name_is_invalid_on_types_without_searching()
    {
        var result = await Send(types: ["Partners", "Invoices"]);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        var error = Assert.Single(result.ValidationErrors);
        Assert.Equal(nameof(SearchRecordsQuery.Types), error.Identifier);
        Assert.Contains("Invoices", error.ErrorMessage, StringComparison.Ordinal);
        Assert.Equal(0, _repository.SearchCalls);
    }

    [Fact]
    public async Task An_empty_type_list_means_every_readable_type()
    {
        await Send(types: []);

        Assert.Null(_repository.LastCriteria!.SelectedTypes);
    }

    [Fact]
    public async Task The_total_is_the_facet_sum_over_the_selected_types_and_facets_are_ordered_by_count()
    {
        _repository.Page = new SearchPage(
            [],
            Counts((SrmModule.Partners, 12), (SrmModule.Projects, 31), (SrmModule.Notes, 5)));

        var result = await Send(types: ["Partners", "Notes"], pageSize: 10);

        Assert.Equal(17, result.Value.Page.TotalCount);
        Assert.Equal(2, result.Value.Page.TotalPages);
        Assert.Equal(
            [("Projects", 31), ("Partners", 12), ("Notes", 5)],
            result.Value.TypeFacets.Select(f => (f.Key, f.Count)));
    }

    [Fact]
    public async Task Without_a_selection_the_total_is_the_sum_of_every_facet()
    {
        _repository.Page = new SearchPage([], Counts((SrmModule.Partners, 12), (SrmModule.Projects, 31)));

        var result = await Send(pageNumber: 2, pageSize: 5);

        Assert.Equal(43, result.Value.Page.TotalCount);
        Assert.Equal(2, result.Value.Page.PageNumber);
        Assert.Equal(5, result.Value.Page.PageSize);
        Assert.Equal((2, 5), _repository.LastPaging);
    }

    [Fact]
    public async Task The_page_is_mapped_with_readable_parents_and_responsible_names()
    {
        var missingUser = Guid.NewGuid();
        var contact = Row(SrmModule.Contacts, partner: PartnerId, responsible: null);
        var project = Row(SrmModule.Projects, partner: PartnerId, campaign: CampaignId, responsible: UserId,
            status: "InProgress");
        var task = Row(SrmModule.Tasks, campaign: CampaignId, responsible: missingUser);
        _repository.Page = new SearchPage(
            [contact, project, task], Counts((SrmModule.Contacts, 1), (SrmModule.Projects, 1), (SrmModule.Tasks, 1)));

        // Partners unreadable: the contact loses its parent, the project falls back to its campaign.
        var result = await Send(readable: [.. All.Except([SrmModule.Partners])]);

        var items = result.Value.Page.Items.ToList();
        Assert.Equal([contact.EntityId, project.EntityId, task.EntityId], items.Select(i => i.EntityId));

        Assert.Null(items[0].Parent);
        Assert.Null(items[0].Responsible);

        Assert.Equal("Campaigns", items[1].Parent!.EntityType);
        Assert.Equal("Water 2026", items[1].Parent!.Name);
        Assert.Equal("Amina Yusuf", items[1].Responsible!.Name);
        Assert.Equal("In Progress", items[1].StatusDisplayName);

        Assert.Equal(missingUser.ToString(), items[2].Responsible!.Name);

        // A partner's name never reaches a caller who cannot read partners: it is not even asked for.
        Assert.DoesNotContain(_entityNames.Asked, r => r.EntityType == SrmModule.Partners);
        Assert.All(_entityNames.Asked, r => Assert.Equal(SrmModule.Campaigns, r.EntityType));
        Assert.Single(_userNames.Batches);
    }

    [Fact]
    public async Task An_empty_page_resolves_no_users()
    {
        await Send();

        Assert.Empty(_userNames.Batches);
    }

    // ── Field facets (spec §4.4) ──

    [Fact]
    public async Task Field_facets_are_read_over_the_page_criteria_top_ten_and_labelled()
    {
        var tag = Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates.Tag.Create("WASH");
        _facetNames = new FacetNames([tag], users: new FakeUserNames(new() { [UserId] = "Amina Yusuf" }));
        _repository.Facets = new SearchFacetCounts(
            null, [new SearchIdCount(tag.Id, 4)], [], [new SearchIdCount(UserId, 2)]);
        _repository.Page = new SearchPage([], Counts((SrmModule.Projects, 4)));

        var result = await Send(types: ["Partners", "Projects"]);

        Assert.Equal(1, _repository.FacetCalls);
        Assert.Equal(SearchRecordsQuery.FacetBuckets, _repository.LastFacetTop);
        Assert.Equal(10, SearchRecordsQuery.FacetBuckets);
        Assert.Same(_repository.LastCriteria, _repository.LastFacetCriteria);
        Assert.Equal([(tag.Id, "WASH", 4)], result.Value.Facets.Tags.Select(f => (f.Id, f.Name, f.Count)));
        Assert.Equal([(UserId, "Amina Yusuf", 2)], result.Value.Facets.Responsible.Select(f => (f.Id, f.Name, f.Count)));
        Assert.Null(result.Value.Facets.Status);
    }

    [Fact]
    public async Task With_exactly_one_selected_type_the_status_facet_is_labelled_by_that_type()
    {
        _repository.Facets = SearchFacetCounts.Empty with { Statuses = [new SearchKeyCount("InProgress", 3)] };
        _repository.Page = new SearchPage([], Counts((SrmModule.Projects, 3)));

        var result = await Send(types: ["Projects", "Notes"], readable: [SrmModule.Projects]);

        Assert.Equal([SrmModule.Projects], _repository.LastFacetCriteria!.SelectedTypes!);
        var status = Assert.Single(result.Value.Facets.Status!);
        Assert.Equal(("InProgress", "In Progress", 3), (status.Key, status.DisplayName, status.Count));
    }

    [Fact]
    public async Task The_total_equals_the_sum_of_the_type_facets_when_nothing_is_selected()
    {
        _repository.Page = new SearchPage(
            [], Counts((SrmModule.Partners, 12), (SrmModule.Projects, 31), (SrmModule.Tasks, 2)));

        var result = await Send();

        Assert.Equal(result.Value.TypeFacets.Sum(f => f.Count), result.Value.Page.TotalCount);
    }

    [Fact]
    public async Task With_no_hit_the_field_facets_are_not_read()
    {
        _repository.Page = new SearchPage([], Counts((SrmModule.Notes, 4)));
        _repository.Facets = new SearchFacetCounts(null, [new SearchIdCount(Guid.NewGuid(), 1)], [], []);

        var empty = await Send(types: ["Partners"]);
        var none = await Send(types: ["Notes"], readable: [SrmModule.Partners]);

        Assert.Equal(0, _repository.FacetCalls);
        Assert.Empty(empty.Value.Facets.Tags);
        Assert.Empty(empty.Value.Facets.Countries);
        Assert.Empty(empty.Value.Facets.Responsible);
        Assert.Null(empty.Value.Facets.Status);
        Assert.Empty(none.Value.Facets.Tags);
        Assert.Null(none.Value.Facets.Status);
    }

    [Fact]
    public async Task An_invalid_request_reads_no_facets()
    {
        await Send(q: "a1 b2 c3 d4 e5 f6 g7 h8 i9");
        await Send(types: ["Invoices"]);

        Assert.Equal(0, _repository.FacetCalls);
    }

    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
