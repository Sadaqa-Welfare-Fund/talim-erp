using Ardalis.Result;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Search;
using Talim.Erp.Srm.Application.Features.Search.Queries.QuickSearch;
using static Talim.Erp.Srm.Application.UnitTests.Search.SearchRows;

namespace Talim.Erp.Srm.Application.UnitTests.Search;

/// <summary>The palette handler: the 400s that need the normalised text, the criteria it builds and how groups are
/// assembled.</summary>
public class QuickSearchQueryHandlerTests
{
    private static readonly SrmModule[] All = [.. Ardalis.SmartEnum.SmartEnum<SrmModule>.List];
    private static readonly Guid PartnerId = Guid.NewGuid();

    private readonly FakeSearchReadRepository _repository = new();
    private readonly FakeEntityNames _entityNames = new(new()
    {
        [new InteractionEntityReference(SrmModule.Partners, PartnerId)] = "Clean Water Initiative Kenya",
    });
    private readonly FakeUserNames _userNames = new();

    private Task<Result<QuickSearchResult>> Send(
        string? q = "water", int perType = 5, IReadOnlyCollection<SrmModule>? readable = null,
        IReadOnlyList<string>? types = null) =>
        new QuickSearchQueryHandler(_repository, new SearchHitNamer(_repository, _entityNames, _userNames))
            .Handle(new QuickSearchQuery(q, perType, readable ?? All, types), CancellationToken.None)
            .AsTask();

    [Theory]
    [InlineData("a")]
    [InlineData("a b c")]
    [InlineData("--")]
    [InlineData("a-b")]
    public async Task A_query_without_a_token_of_two_alphanumerics_is_refused_on_q(string q)
    {
        var result = await Send(q: q);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == nameof(QuickSearchQuery.Q));
        Assert.Equal(0, _repository.QuickCalls);
    }

    [Fact]
    public async Task Nine_tokens_are_refused_on_q()
    {
        var result = await Send(q: "aa bb cc dd ee ff gg hh ii");

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == nameof(QuickSearchQuery.Q));
        Assert.Equal(0, _repository.QuickCalls);
    }

    [Fact]
    public async Task One_short_token_of_two_characters_is_enough()
    {
        var result = await Send(q: "a KE");

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal(["a", "ke"], _repository.LastCriteria!.Tokens.Select(t => t.Text));
    }

    [Fact]
    public async Task The_criteria_cover_every_readable_type_by_relevance_with_the_per_type_cap()
    {
        await Send(q: "Water", perType: 3, readable: [SrmModule.Partners, SrmModule.Notes]);

        var criteria = _repository.LastCriteria!;
        Assert.Equal("water", criteria.NormalizedQuery);
        Assert.Null(criteria.SelectedTypes);
        Assert.Equal([SrmModule.Partners, SrmModule.Notes], criteria.ReadableTypes);
        Assert.Equal(SearchSort.Relevance, criteria.Sort);
        Assert.Equal(3, _repository.LastPerType);
    }

    [Fact]
    public async Task Groups_keep_their_order_and_counts_and_the_total_is_their_sum()
    {
        var contact = Row(SrmModule.Contacts, partner: PartnerId);
        var partner = Row(SrmModule.Partners);
        _repository.Groups =
        [
            new SearchQuickGroup(SrmModule.Contacts, 7, [contact]),
            new SearchQuickGroup(SrmModule.Partners, 2, [partner]),
        ];

        var result = await Send();

        Assert.Equal(9, result.Value.Total);
        Assert.Equal(["Contacts", "Partners"], result.Value.Groups.Select(g => g.EntityType));
        Assert.Equal([7, 2], result.Value.Groups.Select(g => g.Count));
        var hit = Assert.Single(result.Value.Groups[0].Items);
        Assert.Equal(contact.EntityId, hit.EntityId);
        Assert.Equal("Clean Water Initiative Kenya", hit.Parent!.Name);
    }

    [Fact]
    public async Task No_hits_is_an_empty_answer()
    {
        var result = await Send();

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Empty(result.Value.Groups);
        Assert.Equal(0, result.Value.Total);
    }

    [Fact]
    public async Task The_palette_never_reads_the_field_facets()
    {
        await Send();

        Assert.Equal(0, _repository.FacetCalls);
    }

    // ---- types ----

    [Fact]
    public async Task Requested_types_resolve_case_insensitively_without_duplicates()
    {
        var result = await Send(types: ["projects", "Partners", "PROJECTS"]);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal([SrmModule.Projects, SrmModule.Partners], _repository.LastCriteria!.SelectedTypes!);
    }

    [Fact]
    public async Task A_requested_type_the_caller_cannot_read_is_dropped()
    {
        await Send(readable: [SrmModule.Partners], types: ["Partners", "Notes"]);

        Assert.Equal([SrmModule.Partners], _repository.LastCriteria!.SelectedTypes!);
    }

    [Fact]
    public async Task When_every_requested_type_is_unreadable_there_are_no_groups_and_no_search()
    {
        _repository.Groups = [new SearchQuickGroup(SrmModule.Partners, 2, [Row(SrmModule.Partners)])];

        var result = await Send(readable: [SrmModule.Partners], types: ["Notes"]);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Empty(result.Value.Groups);
        Assert.Equal(0, result.Value.Total);
        Assert.Equal(0, _repository.QuickCalls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task No_or_empty_types_mean_every_readable_type(bool empty)
    {
        await Send(types: empty ? [] : null);

        Assert.Null(_repository.LastCriteria!.SelectedTypes);
    }

    [Fact]
    public async Task An_unknown_type_name_is_invalid_on_types_without_searching()
    {
        var result = await Send(types: ["Partners", "Widgets"]);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        var error = Assert.Single(result.ValidationErrors);
        Assert.Equal(nameof(QuickSearchQuery.Types), error.Identifier);
        Assert.Contains("Widgets", error.ErrorMessage);
        Assert.Equal(0, _repository.QuickCalls);
    }
}
