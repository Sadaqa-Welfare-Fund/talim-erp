using System.Text.Json;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Features.Search.Queries.QuickSearch;
using Talim.Erp.Srm.Application.Features.Search.Queries.SearchRecords;

namespace Talim.Erp.Srm.Application.UnitTests.Search;

/// <summary>
/// The stateless 400s of both search queries (spec §3.2): query length, unknown type and sort names, paging bounds
/// and depth, and the quick endpoint's <c>q</c>/<c>perType</c>. The token-count limit needs the normalised text and
/// is the handler's (see the handler tests).
/// </summary>
public class SearchRecordsQueryValidatorTests
{
    private static readonly SearchRecordsQueryValidator Validator = new();
    private static readonly QuickSearchQueryValidator QuickValidator = new();

    private static SearchRecordsQuery Query(
        string? q = null, IReadOnlyList<string>? types = null, string? sort = null, int pageNumber = 1,
        int pageSize = 20) =>
        new(q, types, sort, [SrmModule.Partners], null, pageNumber, pageSize);

    private static bool IsValid(SearchRecordsQuery query) => Validator.Validate(query).IsValid;

    [Fact]
    public void The_defaults_are_valid_even_without_readable_types()
    {
        // The bounds arch test builds the query with nulls for every non-paging argument.
        Assert.True(IsValid(new SearchRecordsQuery(null, null, null, null!, null, 1, 20)));
    }

    [Fact]
    public void A_query_of_200_characters_is_accepted_and_201_refused_on_q()
    {
        Assert.True(IsValid(Query(q: new string('a', 200))));
        Assert.True(IsValid(Query(q: "  " + new string('a', 200) + "  ")));

        var result = Validator.Validate(Query(q: new string('a', 201)));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(SearchRecordsQuery.Q));
    }

    /// <summary>Padding is trimmed before the 200-character rule, but a raw value over the hard cap is refused so
    /// padded input never reaches the database.</summary>
    [Fact]
    public void A_raw_query_over_the_hard_cap_is_refused_even_when_it_trims_short()
    {
        var padded = new string(' ', SearchRecordsQuery.MaxRawQueryLength) + "water";

        var result = Validator.Validate(Query(q: padded));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(SearchRecordsQuery.Q));
        Assert.True(IsValid(Query(q: new string(' ', SearchRecordsQuery.MaxRawQueryLength - 5) + "water")));
    }

    [Fact]
    public void Known_type_names_are_accepted_in_any_case()
    {
        Assert.True(IsValid(Query(types: ["Partners", "projects", "NOTES"])));
        Assert.True(IsValid(Query(types: [])));
    }

    [Fact]
    public void An_unknown_type_name_is_refused_naming_it_and_the_valid_ones()
    {
        var result = Validator.Validate(Query(types: ["Partners", "Invoices"]));

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Contains("Invoices", error.ErrorMessage, StringComparison.Ordinal);
        Assert.Contains("Campaigns", error.ErrorMessage, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("relevance")]
    [InlineData("updated")]
    [InlineData("Updated")]
    public void A_known_sort_is_accepted(string sort)
    {
        Assert.True(IsValid(Query(sort: sort)));
    }

    [Fact]
    public void An_unknown_sort_is_refused()
    {
        var result = Validator.Validate(Query(sort: "oldest"));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(SearchRecordsQuery.Sort));
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    [InlineData(int.MaxValue, 100)]
    public void Paging_outside_the_bounds_is_refused(int pageNumber, int pageSize)
    {
        Assert.False(IsValid(Query(pageNumber: pageNumber, pageSize: pageSize)));
    }

    [Fact]
    public void The_depth_ceiling_is_a_thousand_rows_reported_on_the_page_number()
    {
        Assert.True(IsValid(Query(pageNumber: 10, pageSize: 100)));
        Assert.True(IsValid(Query(pageNumber: 50, pageSize: 20)));

        var result = Validator.Validate(Query(pageNumber: 51, pageSize: 20));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(SearchRecordsQuery.PageNumber));
    }

    // ---- quick ----------------------------------------------------------------------------------------------

    private static QuickSearchQuery Quick(string? q = "water", int perType = 5, IReadOnlyList<string>? types = null) =>
        new(q, perType, [SrmModule.Partners], types);

    [Fact]
    public void Quick_accepts_known_type_names_in_any_case_and_no_types_at_all()
    {
        Assert.True(QuickValidator.Validate(Quick(types: ["partners", "NOTES"])).IsValid);
        Assert.True(QuickValidator.Validate(Quick(types: [])).IsValid);
        Assert.True(QuickValidator.Validate(Quick(types: null)).IsValid);
    }

    [Fact]
    public void Quick_refuses_an_unknown_type_on_types_naming_it_and_the_valid_ones()
    {
        var result = QuickValidator.Validate(Quick(types: ["Partners", "Widgets"]));

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(QuickSearchQuery.Types), error.PropertyName);
        Assert.Contains("Widgets", error.ErrorMessage);
        Assert.Contains("Valid types:", error.ErrorMessage);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Quick_requires_a_query(string? q)
    {
        var result = QuickValidator.Validate(Quick(q));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(QuickSearchQuery.Q));
    }

    [Fact]
    public void Quick_refuses_a_query_over_200_characters()
    {
        Assert.True(QuickValidator.Validate(Quick(new string('a', 200))).IsValid);
        Assert.False(QuickValidator.Validate(Quick(new string('a', 201))).IsValid);
    }

    [Fact]
    public void Quick_refuses_a_raw_query_over_the_hard_cap()
    {
        var padded = new string(' ', QuickSearchQuery.MaxRawQueryLength) + "water";

        Assert.False(QuickValidator.Validate(Quick(padded)).IsValid);
        Assert.True(QuickValidator.Validate(Quick(new string(' ', QuickSearchQuery.MaxRawQueryLength - 5) + "water")).IsValid);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(10, true)]
    [InlineData(0, false)]
    [InlineData(11, false)]
    public void Quick_per_type_is_between_one_and_ten(int perType, bool valid)
    {
        Assert.Equal(valid, QuickValidator.Validate(Quick(perType: perType)).IsValid);
    }

    // ---- wire contract --------------------------------------------------------------------------------------

    /// <summary>A change-4 member (e.g. <c>filter</c>) sent to a change-3 server must fail loudly, never be
    /// silently ignored. FastEndpoints deserialises with System.Text.Json web defaults and turns a
    /// <see cref="JsonException"/> into a 400; this pins that the request type itself refuses unknown members.
    /// </summary>
    [Fact]
    public void The_request_refuses_an_unknown_json_member()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<SearchRecordsRequest>(
            """{ "q": "water", "filter": { "op": "and" } }""", options));
    }

    [Fact]
    public void The_request_defaults_paging_when_omitted()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        var request = JsonSerializer.Deserialize<SearchRecordsRequest>(
            """{ "q": "water", "types": ["Partners"], "sort": "updated" }""", options)!;

        Assert.Equal("water", request.Q);
        Assert.Equal(["Partners"], request.Types!);
        Assert.Equal("updated", request.Sort);
        Assert.Equal(1, request.PageNumber);
        Assert.Equal(20, request.PageSize);
    }
}
