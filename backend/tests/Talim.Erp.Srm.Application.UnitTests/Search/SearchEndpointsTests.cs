using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Api.Endpoints.Search;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Search.Queries.QuickSearch;
using Talim.Erp.Srm.Application.Features.Search.Queries.SearchRecords;

namespace Talim.Erp.Srm.Application.UnitTests.Search;

/// <summary>
/// The two search endpoints: readable types come from the caller's permissions (the handler holds no permission
/// logic), the request is copied into the query, and the result is mapped onto the wire contract.
/// </summary>
public class SearchEndpointsTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid PartnerId = Guid.NewGuid();
    private static readonly Guid TagId = Guid.NewGuid();
    private static readonly Guid CountryId = Guid.NewGuid();
    private static readonly DateTimeOffset Updated = new(2026, 11, 30, 10, 12, 0, TimeSpan.Zero);

    private readonly Mock<IMediator> _mediator = new();
    private readonly Mock<ICurrentUserPermissions> _permissions = new();
    private readonly Mock<ICurrentUserContext> _currentUser = new();

    public SearchEndpointsTests()
    {
        _permissions
            .Setup(p => p.GetPermissionsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<string>
            {
                SrmModule.Partners.ReadPermission,
                SrmModule.Notes.ReadPermission,
                "srm.access",
            });
        _currentUser.SetupGet(c => c.LocalUserId).Returns(UserId);
    }

    private static SearchHitDto Hit() => new(
        "Contacts", Guid.NewGuid(), "Amina Yusuf", null, null, "Active", "Active",
        new SearchParentDto("Partners", PartnerId, "Clean Water Initiative Kenya"),
        new UserRefDto(UserId, "Amina Yusuf"), Updated);

    [Fact]
    public async Task Search_passes_the_readable_types_and_the_request_and_maps_the_page()
    {
        SearchRecordsQuery? sent = null;
        var hit = Hit();
        _mediator
            .Setup(m => m.Send(It.IsAny<SearchRecordsQuery>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<SearchRecordsResult>>, CancellationToken>((q, _) => sent = (SearchRecordsQuery)q)
            .Returns(ValueTask.FromResult(Result<SearchRecordsResult>.Success(new SearchRecordsResult(
                new PaginationResult<SearchHitDto>([hit], 43, 2, 20),
                [new SearchTypeFacetDto("Partners", 31), new SearchTypeFacetDto("Notes", 12)],
                ["Projects"],
                new SearchFieldFacetsDto(
                    [new SearchStatusFacetDto("Active", "Active", 9)],
                    [new SearchRefFacetDto(TagId, "WASH", 7)],
                    [new SearchRefFacetDto(CountryId, "Kenya", 5)],
                    [new SearchRefFacetDto(UserId, "Amina Yusuf", 3)])))));

        var endpoint = Factory.Create<SearchRecordsEndpoint>(_mediator.Object, _permissions.Object, _currentUser.Object);
        var result = await endpoint.ExecuteAsync(
            new SearchRecordsRequest("water", ["Partners", "Projects"], "updated", 2, 20), CancellationToken.None);

        Assert.NotNull(sent);
        Assert.Equal("water", sent.Q);
        Assert.Equal(["Partners", "Projects"], sent.Types!);
        Assert.Equal("updated", sent.Sort);
        Assert.Equal(UserId, sent.LocalUserId);
        Assert.Equal((2, 20), (sent.PageNumber, sent.PageSize));
        Assert.Equal([SrmModule.Partners, SrmModule.Notes], sent.ReadableTypes.OrderBy(m => m.Value));

        var ok = Assert.IsType<Ok<SearchResponse>>(result.Result);
        var body = ok.Value!;
        Assert.Equal((2, 20, 43, 3), (body.Page, body.PageSize, body.TotalCount, body.TotalPages));
        Assert.Equal(["Projects"], body.IgnoredTypes);
        Assert.Equal([("Partners", 31), ("Notes", 12)], body.Facets.Types.Select(f => (f.Key, f.Count)));
        Assert.Equal([new SearchStatusFacetResponse("Active", "Active", 9)], body.Facets.Status!);
        Assert.Equal([new SearchRefFacetResponse(TagId, "WASH", 7)], body.Facets.Tags);
        Assert.Equal([new SearchRefFacetResponse(CountryId, "Kenya", 5)], body.Facets.Countries);
        Assert.Equal([new SearchRefFacetResponse(UserId, "Amina Yusuf", 3)], body.Facets.Responsible);

        var item = Assert.Single(body.Items);
        Assert.Equal(hit.EntityId, item.EntityId);
        Assert.Equal("Contacts", item.EntityType);
        Assert.Equal("Active", item.StatusDisplayName);
        Assert.Equal(new SearchParentResponse("Partners", PartnerId, "Clean Water Initiative Kenya"), item.Parent);
        Assert.Equal(new UserRefResponse(UserId, "Amina Yusuf"), item.Responsible);
        Assert.Equal(Updated, item.UpdatedOnUtc);
    }

    [Fact]
    public async Task Search_maps_an_invalid_result_to_a_validation_problem()
    {
        _mediator
            .Setup(m => m.Send(It.IsAny<SearchRecordsQuery>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.FromResult(Result<SearchRecordsResult>.Invalid(
                new ValidationError { Identifier = "Q", ErrorMessage = "Too many tokens." })));

        var endpoint = Factory.Create<SearchRecordsEndpoint>(_mediator.Object, _permissions.Object, _currentUser.Object);
        var result = await endpoint.ExecuteAsync(new SearchRecordsRequest("a b c d e f g h i"), CancellationToken.None);

        var problem = Assert.IsType<ValidationProblem>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.StatusCode);
    }

    [Fact]
    public async Task Search_maps_the_filter_tree_into_the_query_shape_for_shape()
    {
        SearchRecordsQuery? sent = null;
        _mediator
            .Setup(m => m.Send(It.IsAny<SearchRecordsQuery>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<SearchRecordsResult>>, CancellationToken>((q, _) => sent = (SearchRecordsQuery)q)
            .Returns(ValueTask.FromResult(Result<SearchRecordsResult>.Success(new SearchRecordsResult(
                new PaginationResult<SearchHitDto>([], 0, 1, 20), [], [], SearchFieldFacetsDto.Empty))));
        var request = System.Text.Json.JsonSerializer.Deserialize<SearchRecordsRequest>(
            """
            { "filter": { "match": "any", "conditions": [
                { "field": "paused", "operator": "is", "values": [true] },
                { "field": "tag", "operator": "in", "values": ["abc", null, 12, {"x": 1}] },
                { "field": "responsible", "operator": "isEmpty" },
                { "group": { "match": "all", "conditions": [ { "field": "status", "operator": "in", "values": ["Active"] } ] } },
                null
            ] } }
            """, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;

        var endpoint = Factory.Create<SearchRecordsEndpoint>(_mediator.Object, _permissions.Object, _currentUser.Object);
        await endpoint.ExecuteAsync(request, CancellationToken.None);

        var filter = sent!.Filter!;
        Assert.Equal("any", filter.Match);
        Assert.Equal(5, filter.Conditions!.Count);
        Assert.Equal(new SearchConditionInput("paused", "is", filter.Conditions[0]!.Values, null), filter.Conditions[0]);
        Assert.Equal(["true"], filter.Conditions[0]!.Values!);
        Assert.Equal(["abc", null, "12", "{\"x\": 1}"], filter.Conditions[1]!.Values!);
        Assert.Null(filter.Conditions[2]!.Values);
        var group = filter.Conditions[3]!.Group!;
        Assert.Null(filter.Conditions[3]!.Field);
        Assert.Equal("all", group.Match);
        Assert.Equal(["Active"], group.Conditions![0]!.Values!);
        Assert.Null(filter.Conditions[4]);
    }

    [Fact]
    public async Task Search_maps_numbers_objects_and_nulls_in_values_to_text_that_is_refused_on_its_path()
    {
        SearchRecordsQuery? sent = null;
        _mediator
            .Setup(m => m.Send(It.IsAny<SearchRecordsQuery>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<SearchRecordsResult>>, CancellationToken>((q, _) => sent = (SearchRecordsQuery)q)
            .Returns(ValueTask.FromResult(Result<SearchRecordsResult>.Success(new SearchRecordsResult(
                new PaginationResult<SearchHitDto>([], 0, 1, 20), [], [], SearchFieldFacetsDto.Empty))));
        var request = System.Text.Json.JsonSerializer.Deserialize<SearchRecordsRequest>(
            """
            { "filter": { "match": "all", "conditions": [
                { "field": "tag", "operator": "in", "values": [1, {"a":1}, null] } ] } }
            """,
            new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;

        var endpoint = Factory.Create<SearchRecordsEndpoint>(_mediator.Object, _permissions.Object, _currentUser.Object);
        await endpoint.ExecuteAsync(request, CancellationToken.None);

        Assert.Equal(["1", "{\"a\":1}", null], sent!.Filter!.Conditions![0]!.Values!);
        var parsed = SearchFilterParser.Parse(sent.Filter);
        Assert.Equal(ResultStatus.Invalid, parsed.Status);
        Assert.Equal(
            ["Filter.Conditions[0].Values[0]", "Filter.Conditions[0].Values[1]", "Filter.Conditions[0].Values[2]"],
            parsed.ValidationErrors.Select(e => e.Identifier).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Search_without_a_filter_sends_none()
    {
        SearchRecordsQuery? sent = null;
        _mediator
            .Setup(m => m.Send(It.IsAny<SearchRecordsQuery>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<SearchRecordsResult>>, CancellationToken>((q, _) => sent = (SearchRecordsQuery)q)
            .Returns(ValueTask.FromResult(Result<SearchRecordsResult>.Success(new SearchRecordsResult(
                new PaginationResult<SearchHitDto>([], 0, 1, 20), [], [], SearchFieldFacetsDto.Empty))));

        var endpoint = Factory.Create<SearchRecordsEndpoint>(_mediator.Object, _permissions.Object, _currentUser.Object);
        await endpoint.ExecuteAsync(new SearchRecordsRequest("water"), CancellationToken.None);

        Assert.Null(sent!.Filter);
    }

    [Fact]
    public async Task Quick_defaults_per_type_to_five_and_maps_the_groups()
    {
        QuickSearchQuery? sent = null;
        var hit = Hit();
        _mediator
            .Setup(m => m.Send(It.IsAny<QuickSearchQuery>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<QuickSearchResult>>, CancellationToken>((q, _) => sent = (QuickSearchQuery)q)
            .Returns(ValueTask.FromResult(Result<QuickSearchResult>.Success(new QuickSearchResult(
                [new QuickSearchGroupDto("Contacts", 7, [hit])], 7))));

        var endpoint = Factory.Create<QuickSearchEndpoint>(
            ctx => ctx.Request.QueryString = new QueryString("?q=amina"),
            _mediator.Object,
            _permissions.Object);
        var result = await endpoint.ExecuteAsync(CancellationToken.None);

        Assert.NotNull(sent);
        Assert.Equal("amina", sent.Q);
        Assert.Equal(QuickSearchQuery.DefaultPerType, sent.PerType);
        Assert.Equal([SrmModule.Partners, SrmModule.Notes], sent.ReadableTypes.OrderBy(m => m.Value));

        var ok = Assert.IsType<Ok<QuickSearchResponse>>(result.Result);
        Assert.Equal(7, ok.Value!.Total);
        var group = Assert.Single(ok.Value.Groups);
        Assert.Equal(("Contacts", 7), (group.EntityType, group.Count));
        Assert.Equal(hit.EntityId, Assert.Single(group.Items).EntityId);
    }

    [Fact]
    public async Task Quick_passes_an_explicit_per_type()
    {
        QuickSearchQuery? sent = null;
        _mediator
            .Setup(m => m.Send(It.IsAny<QuickSearchQuery>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<QuickSearchResult>>, CancellationToken>((q, _) => sent = (QuickSearchQuery)q)
            .Returns(ValueTask.FromResult(Result<QuickSearchResult>.Success(new QuickSearchResult([], 0))));

        var endpoint = Factory.Create<QuickSearchEndpoint>(
            ctx => ctx.Request.QueryString = new QueryString("?q=water&perType=3"),
            _mediator.Object,
            _permissions.Object);
        await endpoint.ExecuteAsync(CancellationToken.None);

        Assert.Equal(3, sent!.PerType);
    }

    [Theory]
    [InlineData("?q=water&types=partners,Notes", new[] { "partners", "Notes" })]
    [InlineData("?q=water&types=Partners&types=Notes", new[] { "Partners", "Notes" })]
    [InlineData("?q=water&types=%20Partners%20,%20,Notes%20", new[] { "Partners", "Notes" })]
    public async Task Quick_passes_the_requested_types_split_on_commas(string query, string[] expected)
    {
        var sent = await SendQuickAsync(query);

        Assert.Equal(expected, sent.Types!);
    }

    [Theory]
    [InlineData("?q=water")]
    [InlineData("?q=water&types=")]
    public async Task Quick_without_types_sends_none(string query)
    {
        var sent = await SendQuickAsync(query);

        Assert.Null(sent.Types);
    }

    private async Task<QuickSearchQuery> SendQuickAsync(string query)
    {
        QuickSearchQuery? sent = null;
        _mediator
            .Setup(m => m.Send(It.IsAny<QuickSearchQuery>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<QuickSearchResult>>, CancellationToken>((q, _) => sent = (QuickSearchQuery)q)
            .Returns(ValueTask.FromResult(Result<QuickSearchResult>.Success(new QuickSearchResult([], 0))));

        var endpoint = Factory.Create<QuickSearchEndpoint>(
            ctx => ctx.Request.QueryString = new QueryString(query),
            _mediator.Object,
            _permissions.Object);
        await endpoint.ExecuteAsync(CancellationToken.None);

        return sent!;
    }
}
