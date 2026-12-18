using System.Text.Json;
using Ardalis.Result;
using FluentValidation.Results;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Search;
using Talim.Erp.Srm.Application.Common.Search.Filters;
using Talim.Erp.Srm.Application.Features.Search.Queries.SearchRecords;

namespace Talim.Erp.Srm.Application.UnitTests.Search;

/// <summary>
/// The filter tree of the search page (spec §4.1–4.2): the field registry, the status catalogue, the parsed model,
/// and every 400 — each on its house path (<c>Filter.Conditions[2].Values[0]</c>), never an exception, never ignored.
/// </summary>
public class SearchFilterValidationTests
{
    private static readonly SearchRecordsQueryValidator Validator = new();

    private static readonly Guid TagId = Guid.Parse("7c1f8b8e-2a51-4f8e-9d0b-0b6f3f8f2d11");
    private static readonly Guid CountryId = Guid.Parse("1a2b3c4d-0000-4000-8000-000000000001");

    // ---- builders -------------------------------------------------------------------------------------------

    private static SearchConditionInput F(string? field, string? op, params string?[] values) =>
        new(field, op, values, null);

    private static SearchConditionInput G(string? match, params SearchConditionInput?[] conditions) =>
        new(null, null, null, new SearchFilterInput(match, conditions));

    private static SearchFilterInput AllOf(params SearchConditionInput?[] conditions) => new("all", conditions);

    private static SearchRecordsQuery Query(SearchFilterInput? filter) =>
        new(null, null, null, [SrmModule.Partners], null, 1, 20, filter);

    private static List<ValidationFailure> Errors(SearchFilterInput? filter) =>
        Validator.Validate(Query(filter)).Errors;

    /// <summary>Asserts the filter is refused with (at least) an error on exactly <paramref name="path"/>.</summary>
    private static ValidationFailure RefusedOn(SearchFilterInput filter, string path)
    {
        var errors = Errors(filter);
        Assert.NotEmpty(errors);
        var error = Assert.Single(errors, e => e.PropertyName == path);
        Assert.False(string.IsNullOrWhiteSpace(error.ErrorMessage));

        // The handler refuses the same thing on the same path, without the pipeline.
        var parsed = SearchFilterParser.Parse(filter);
        Assert.Equal(ResultStatus.Invalid, parsed.Status);
        Assert.Contains(parsed.ValidationErrors, e => e.Identifier == path);
        return error;
    }

    private static SearchFilter Parsed(SearchFilterInput filter)
    {
        Assert.Empty(Errors(filter));
        var parsed = SearchFilterParser.Parse(filter);
        Assert.Equal(ResultStatus.Ok, parsed.Status);
        return parsed.Value!;
    }

    private static SearchFieldCondition Single(SearchFilterInput filter) =>
        Assert.IsType<SearchFieldCondition>(Assert.Single(Parsed(filter).Conditions));

    private static SearchFilterInput One(string field, string op, params string?[] values) =>
        AllOf(F(field, op, values));

    // ---- the registry ---------------------------------------------------------------------------------------

    public static TheoryData<string, string, string, SearchValueKind> FieldTable => new()
    {
        { "status", "in,notIn", "Partners,Contacts,Campaigns,Projects,Tasks", SearchValueKind.Status },
        { "priority", "in,notIn", "Projects,Tasks", SearchValueKind.Priority },
        { "tag", "in,all,notIn", "Partners,Contacts,Campaigns,Projects,Tasks,Notes,Documents", SearchValueKind.Id },
        { "country", "in,notIn", "Partners,Contacts,Projects", SearchValueKind.Id },
        {
            "responsible", "in,notIn,isEmpty,isNotEmpty", "Campaigns,Projects,Tasks,Notes,Documents",
            SearchValueKind.UserOrMe
        },
        { "partner", "in,notIn", "Contacts,Projects,Tasks,Notes,Documents", SearchValueKind.Id },
        { "campaign", "in,notIn", "Projects,Tasks,Notes,Documents", SearchValueKind.Id },
        { "project", "in,notIn", "Tasks,Notes,Documents", SearchValueKind.Id },
        { "paused", "is", "Projects", SearchValueKind.Boolean },
        { "blocked", "is", "Tasks", SearchValueKind.Boolean },
        { "overdue", "is", "Tasks", SearchValueKind.Boolean },
        { "due", "between,before,after", "Tasks", SearchValueKind.Date },
        { "recordType", "in,notIn", "Partners,Campaigns,Projects,Tasks,Documents", SearchValueKind.Id },
        {
            "updated", "between,before,after", "Partners,Contacts,Campaigns,Projects,Tasks,Notes,Documents",
            SearchValueKind.Date
        },
        {
            "created", "between,before,after", "Partners,Contacts,Campaigns,Projects,Tasks,Notes,Documents",
            SearchValueKind.Date
        },
    };

    [Theory]
    [MemberData(nameof(FieldTable))]
    public void Every_field_declares_its_operators_types_and_value_kind(
        string wire, string operators, string types, SearchValueKind kind)
    {
        var field = SearchField.FromName(wire);

        Assert.Equal(
            operators.Split(',').Order(StringComparer.Ordinal),
            field.Operators.Select(op => op.WireName()).Order(StringComparer.Ordinal));
        Assert.Equal(
            types.Split(',').Order(StringComparer.Ordinal),
            field.ApplicableTypes.Select(t => t.Name).Order(StringComparer.Ordinal));
        Assert.Equal(kind, field.ValueKind);
        Assert.All(field.ApplicableTypes, t => Assert.True(field.AppliesTo(t)));
    }

    [Fact]
    public void The_registry_has_exactly_the_fifteen_spec_fields_and_no_type_field()
    {
        Assert.Equal(15, SearchField.List.Count);
        Assert.False(SearchField.TryFromName("type", ignoreCase: true, out _));
    }

    [Fact]
    public void Negative_operators_are_notIn_isEmpty_and_is_false()
    {
        IReadOnlyList<SearchValue> none = [];
        IReadOnlyList<SearchValue> ids = [new SearchIdValue(TagId)];

        Assert.True(SearchField.Tag.IsNegative(SearchOperator.NotIn, ids));
        Assert.True(SearchField.Responsible.IsNegative(SearchOperator.IsEmpty, none));
        Assert.True(SearchField.Paused.IsNegative(SearchOperator.Is, [new SearchBooleanValue(false)]));

        Assert.False(SearchField.Tag.IsNegative(SearchOperator.In, ids));
        Assert.False(SearchField.Tag.IsNegative(SearchOperator.All, ids));
        Assert.False(SearchField.Responsible.IsNegative(SearchOperator.IsNotEmpty, none));
        Assert.False(SearchField.Paused.IsNegative(SearchOperator.Is, [new SearchBooleanValue(true)]));
        Assert.False(SearchField.Due.IsNegative(
            SearchOperator.Between, [new SearchDateValue(new(2026, 1, 1)), new SearchDateValue(new(2026, 1, 2))]));
        Assert.False(SearchField.Updated.IsNegative(SearchOperator.Before, [new SearchDateValue(new(2026, 1, 1))]));
        Assert.False(SearchField.Updated.IsNegative(SearchOperator.After, [new SearchDateValue(new(2026, 1, 1))]));
    }

    [Fact]
    public void A_parsed_condition_reports_its_negativity()
    {
        Assert.True(Single(One("status", "notIn", "Archived")).IsNegative);
        Assert.False(Single(One("status", "in", "Archived")).IsNegative);
        Assert.True(Single(One("blocked", "is", "false")).IsNegative);
    }

    // ---- the status catalogue -------------------------------------------------------------------------------

    [Fact]
    public void The_status_catalogue_lists_each_types_statuses_from_the_domain()
    {
        var byType = SearchStatusCatalog.ByType;

        Assert.Equal(["Draft", "Active", "Suspended", "Archived"], byType[SrmModule.Partners]);
        Assert.Equal(["Draft", "Planned", "Active", "Completed", "Archived"], byType[SrmModule.Campaigns]);
        Assert.Equal(
            ["Draft", "Proposal", "Planned", "InProgress", "Completed", "Rejected", "Cancelled"],
            byType[SrmModule.Projects]);
        Assert.Equal(["Pending", "InProgress", "Completed", "Cancelled"], byType[SrmModule.Tasks]);
        Assert.Equal(["Active", "Inactive"], byType[SrmModule.Contacts]);
        Assert.False(byType.ContainsKey(SrmModule.Notes));
        Assert.False(byType.ContainsKey(SrmModule.Documents));
    }

    [Theory]
    [InlineData("Draft", "Partners,Campaigns,Projects")]
    [InlineData("Active", "Partners,Campaigns,Contacts")]
    [InlineData("Completed", "Campaigns,Projects,Tasks")]
    [InlineData("Archived", "Partners,Campaigns")]
    [InlineData("InProgress", "Projects,Tasks")]
    [InlineData("Cancelled", "Projects,Tasks")]
    [InlineData("Planned", "Campaigns,Projects")]
    public void Shared_status_names_match_the_spec_table(string status, string types)
    {
        var holders = SearchStatusCatalog.ByType.Where(p => p.Value.Contains(status)).Select(p => p.Key.Name);

        Assert.Equal(types.Split(',').Order(StringComparer.Ordinal), holders.Order(StringComparer.Ordinal));
    }

    // ---- the parsed model -----------------------------------------------------------------------------------

    [Fact]
    public void No_filter_is_valid_and_parses_to_null()
    {
        Assert.Empty(Errors(null));
        var parsed = SearchFilterParser.Parse(null);
        Assert.Equal(ResultStatus.Ok, parsed.Status);
        Assert.Null(parsed.Value);
    }

    [Fact]
    public void The_spec_example_parses_into_the_model()
    {
        var filter = Parsed(new SearchFilterInput("all",
        [
            F("status", "in", "Active", "Draft"),
            F("tag", "in", TagId.ToString()),
            G("any", F("country", "in", CountryId.ToString()), F("responsible", "in", "me")),
        ]));

        Assert.Equal(SearchMatch.All, filter.Match);
        Assert.Equal(3, filter.Conditions.Count);

        var status = Assert.IsType<SearchFieldCondition>(filter.Conditions[0]);
        Assert.Same(SearchField.Status, status.Field);
        Assert.Equal(SearchOperator.In, status.Operator);
        Assert.Equal<SearchValue>(
            [new SearchStatusValue(null, "Active"), new SearchStatusValue(null, "Draft")], status.Values);

        var tag = Assert.IsType<SearchFieldCondition>(filter.Conditions[1]);
        Assert.Same(SearchField.Tag, tag.Field);
        Assert.Equal<SearchValue>([new SearchIdValue(TagId)], tag.Values);

        var group = Assert.IsType<SearchGroupCondition>(filter.Conditions[2]).Group;
        Assert.Equal(SearchMatch.Any, group.Match);
        var country = Assert.IsType<SearchFieldCondition>(group.Conditions[0]);
        Assert.Same(SearchField.Country, country.Field);
        Assert.Equal<SearchValue>([new SearchIdValue(CountryId)], country.Values);
        var responsible = Assert.IsType<SearchFieldCondition>(group.Conditions[1]);
        Assert.Same(SearchField.Responsible, responsible.Field);
        Assert.Equal<SearchValue>([SearchMeValue.Instance], responsible.Values);
    }

    [Fact]
    public void Wire_names_match_ignoring_case_like_type_names()
    {
        var filter = Parsed(new SearchFilterInput("ANY", [F("RecordType", "NOTIN", TagId.ToString())]));

        Assert.Equal(SearchMatch.Any, filter.Match);
        var condition = Assert.IsType<SearchFieldCondition>(Assert.Single(filter.Conditions));
        Assert.Same(SearchField.RecordType, condition.Field);
        Assert.Equal(SearchOperator.NotIn, condition.Operator);
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    [InlineData("TRUE", true)]
    public void Booleans_parse(string raw, bool expected)
    {
        Assert.Equal<SearchValue>([new SearchBooleanValue(expected)], Single(One("paused", "is", raw)).Values);
    }

    [Fact]
    public void Priorities_parse_to_their_stored_spelling()
    {
        Assert.Equal<SearchValue>(
            [new SearchPriorityValue("Low"), new SearchPriorityValue("Urgent")],
            Single(One("priority", "in", "Low", "urgent")).Values);
    }

    [Fact]
    public void Dates_parse_as_iso_days()
    {
        var condition = Single(One("due", "between", "2026-01-31", "2026-02-01"));

        Assert.Equal<SearchValue>(
            [new SearchDateValue(new DateOnly(2026, 1, 31)), new SearchDateValue(new DateOnly(2026, 2, 1))],
            condition.Values);
        Assert.Equal<SearchValue>(
            [new SearchDateValue(new DateOnly(2026, 3, 1))], Single(One("created", "before", "2026-03-01")).Values);
        Assert.Equal<SearchValue>(
            [new SearchDateValue(new DateOnly(2026, 3, 1))], Single(One("updated", "after", "2026-03-01")).Values);
    }

    [Fact]
    public void A_between_of_one_day_is_valid()
    {
        Assert.Equal(2, Single(One("updated", "between", "2026-03-01", "2026-03-01")).Values.Count);
    }

    [Theory]
    [InlineData("me")]
    [InlineData("ME")]
    public void Me_is_accepted_on_responsible_alongside_user_ids(string me)
    {
        var userId = Guid.NewGuid();

        Assert.Equal<SearchValue>(
            [SearchMeValue.Instance, new SearchIdValue(userId)],
            Single(One("responsible", "notIn", me, userId.ToString())).Values);
    }

    [Fact]
    public void IsEmpty_and_isNotEmpty_take_no_values_null_or_empty()
    {
        Assert.Empty(Single(AllOf(new SearchConditionInput("responsible", "isEmpty", null, null))).Values);
        Assert.Empty(Single(One("responsible", "isNotEmpty")).Values);
    }

    // ---- statuses -------------------------------------------------------------------------------------------

    [Fact]
    public void An_unqualified_status_is_any_type_that_has_it()
    {
        Assert.Equal<SearchValue>(
            [new SearchStatusValue(null, "Inactive"), new SearchStatusValue(null, "InProgress")],
            Single(One("status", "in", "Inactive", "inprogress")).Values);
    }

    [Fact]
    public void A_qualified_status_narrows_to_its_type()
    {
        Assert.Equal<SearchValue>(
            [new SearchStatusValue(SrmModule.Projects, "InProgress"), new SearchStatusValue(SrmModule.Tasks, "Pending")],
            Single(One("status", "in", "Projects:InProgress", "tasks:pending")).Values);
    }

    [Theory]
    [InlineData("Suspendedd")]
    [InlineData("Overdue")]
    [InlineData("Partners:InProgress")]
    [InlineData("Notes:Active")]
    [InlineData("Invoices:Active")]
    [InlineData("Projects:")]
    [InlineData(":Active")]
    [InlineData("")]
    public void An_unknown_or_misqualified_status_is_refused_on_its_value(string status)
    {
        RefusedOn(One("status", "in", "Active", status), "Filter.Conditions[0].Values[1]");
    }

    // ---- the 400s -------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("type")]
    [InlineData("colour")]
    [InlineData(null)]
    public void An_unknown_or_missing_field_is_refused(string? field)
    {
        RefusedOn(One(field!, "in", "x"), "Filter.Conditions[0].Field");
    }

    [Theory]
    [InlineData("priority", "all")]
    [InlineData("status", "isEmpty")]
    [InlineData("paused", "in")]
    [InlineData("due", "is")]
    [InlineData("tag", "contains")]
    [InlineData("tag", null)]
    public void An_operator_the_field_does_not_allow_is_refused(string field, string? op)
    {
        RefusedOn(One(field, op!, TagId.ToString()), "Filter.Conditions[0].Operator");
    }

    [Fact]
    public void A_malformed_value_is_refused_on_its_house_path()
    {
        var filter = AllOf(
            F("status", "in", "Active"),
            F("tag", "in", TagId.ToString()),
            F("country", "in", "kenya"));

        var error = RefusedOn(filter, "Filter.Conditions[2].Values[0]");
        Assert.Contains("kenya", error.ErrorMessage, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("tag", "in", "not-a-guid")]
    [InlineData("tag", "in", "me")]
    [InlineData("partner", "notIn", "me")]
    [InlineData("recordType", "in", "Grant")]
    [InlineData("responsible", "in", "you")]
    [InlineData("paused", "is", "yes")]
    [InlineData("overdue", "is", "1")]
    [InlineData("priority", "in", "Critical")]
    [InlineData("due", "before", "02/12/2026")]
    [InlineData("due", "before", "2026-13-01")]
    [InlineData("created", "after", "2026-12-02T10:00:00Z")]
    [InlineData("tag", "in", null)]
    public void Each_kind_of_malformed_value_is_refused(string field, string op, string? value)
    {
        RefusedOn(One(field, op, value), "Filter.Conditions[0].Values[0]");
    }

    [Theory]
    [InlineData("tag", "in")]
    [InlineData("tag", "notIn")]
    [InlineData("tag", "all")]
    [InlineData("status", "in")]
    public void A_membership_operator_without_values_is_refused(string field, string op)
    {
        RefusedOn(AllOf(new SearchConditionInput(field, op, null, null)), "Filter.Conditions[0].Values");
        RefusedOn(One(field, op), "Filter.Conditions[0].Values");
    }

    [Theory]
    [InlineData("responsible", "isEmpty", 1)]
    [InlineData("responsible", "isNotEmpty", 1)]
    [InlineData("paused", "is", 0)]
    [InlineData("paused", "is", 2)]
    [InlineData("due", "before", 0)]
    [InlineData("due", "after", 2)]
    [InlineData("updated", "between", 1)]
    [InlineData("updated", "between", 3)]
    public void The_wrong_number_of_values_is_refused(string field, string op, int count)
    {
        var value = field switch
        {
            "responsible" => "me",
            "paused" => "true",
            _ => "2026-01-01",
        };

        RefusedOn(One(field, op, [.. Enumerable.Repeat(value, count)]), "Filter.Conditions[0].Values");
    }

    [Fact]
    public void A_between_whose_start_is_after_its_end_is_refused()
    {
        RefusedOn(One("due", "between", "2026-02-02", "2026-02-01"), "Filter.Conditions[0].Values");
    }

    [Fact]
    public void A_group_inside_a_group_is_refused()
    {
        RefusedOn(
            AllOf(G("any", G("all", F("paused", "is", "true")))),
            "Filter.Conditions[0].Group.Conditions[0].Group");
    }

    [Fact]
    public void Empty_conditions_are_refused_at_the_top_and_in_a_group()
    {
        RefusedOn(new SearchFilterInput("all", []), "Filter.Conditions");
        RefusedOn(new SearchFilterInput("all", null), "Filter.Conditions");
        RefusedOn(AllOf(F("paused", "is", "true"), G("any")), "Filter.Conditions[1].Group.Conditions");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("and")]
    [InlineData("")]
    public void A_missing_or_unknown_match_is_refused(string? match)
    {
        RefusedOn(new SearchFilterInput(match, [F("paused", "is", "true")]), "Filter.Match");
        RefusedOn(AllOf(G(match, F("paused", "is", "true"))), "Filter.Conditions[0].Group.Match");
    }

    [Fact]
    public void A_condition_with_both_a_field_and_a_group_is_refused()
    {
        var both = new SearchConditionInput(
            "paused", "is", ["true"], new SearchFilterInput("all", [F("blocked", "is", "true")]));

        RefusedOn(AllOf(both), "Filter.Conditions[0]");
    }

    [Fact]
    public void A_condition_with_neither_a_field_nor_a_group_is_refused()
    {
        RefusedOn(AllOf(new SearchConditionInput(null, null, null, null)), "Filter.Conditions[0]");
        RefusedOn(AllOf(F("paused", "is", "true"), null), "Filter.Conditions[1]");
    }

    [Fact]
    public void Twenty_field_conditions_counting_group_children_are_accepted()
    {
        var top = Enumerable.Range(0, 15).Select(_ => F("paused", "is", "true"));
        var group = G("any", [.. Enumerable.Range(0, 5).Select(_ => F("blocked", "is", "true"))]);

        var filter = Parsed(new SearchFilterInput("all", [.. top, group]));

        Assert.Equal(16, filter.Conditions.Count);
    }

    [Fact]
    public void Twenty_one_field_conditions_counting_group_children_are_refused()
    {
        var top = Enumerable.Range(0, 15).Select(_ => F("paused", "is", "true"));
        var group = G("any", [.. Enumerable.Range(0, 6).Select(_ => F("blocked", "is", "true"))]);

        RefusedOn(new SearchFilterInput("all", [.. top, group]), "Filter.Conditions");
    }

    [Fact]
    public void Fifty_values_are_accepted_and_fifty_one_refused()
    {
        string[] Ids(int count) => [.. Enumerable.Range(0, count).Select(_ => Guid.NewGuid().ToString())];

        Assert.Equal(50, Single(One("tag", "in", Ids(50))).Values.Count);
        RefusedOn(One("tag", "in", Ids(51)), "Filter.Conditions[0].Values");
    }

    [Theory]
    [InlineData(21)]
    [InlineData(10_000)]
    public void Too_many_conditions_are_refused_once_before_any_is_parsed(int count)
    {
        SearchConditionInput?[] empties = [.. Enumerable.Range(0, count).Select(_ => new SearchConditionInput(null, null, null, null))];

        var errors = Errors(new SearchFilterInput("all", empties));

        var error = Assert.Single(errors);
        Assert.Equal("Filter.Conditions", error.PropertyName);
        var parsed = SearchFilterParser.Parse(new SearchFilterInput("all", empties));
        Assert.Single(parsed.ValidationErrors);
    }

    [Fact]
    public void Too_many_conditions_in_a_group_are_refused_once()
    {
        SearchConditionInput?[] nulls = [.. Enumerable.Range(0, 10_000).Select(_ => (SearchConditionInput?)null)];

        var error = Assert.Single(Errors(AllOf(G("any", nulls))));
        Assert.Equal("Filter.Conditions[0].Group.Conditions", error.PropertyName);
    }

    [Fact]
    public void The_number_of_errors_reported_is_capped()
    {
        string[] bad = [.. Enumerable.Range(0, SearchFilter.MaxValues).Select(i => $"bad-{i}")];
        var filter = new SearchFilterInput(
            "all", [.. Enumerable.Range(0, SearchFilter.MaxFieldConditions).Select(_ => F("tag", "in", bad))]);

        var errors = Errors(filter);

        Assert.InRange(errors.Count, 1, SearchFilterParser.MaxErrors);
        Assert.InRange(SearchFilterParser.Parse(filter).ValidationErrors.Count(), 1, SearchFilterParser.MaxErrors);
    }

    [Theory]
    [InlineData("tag", "in")]
    [InlineData("status", "in")]
    [InlineData("status", "in", "Projects:")]
    [InlineData("priority", "in")]
    [InlineData("due", "before")]
    public void A_long_value_is_truncated_when_echoed(string field, string op, string prefix = "")
    {
        var value = prefix + new string('x', 5_000);

        var error = RefusedOn(One(field, op, value), "Filter.Conditions[0].Values[0]");

        Assert.True(error.ErrorMessage.Length < 400, error.ErrorMessage);
        Assert.Contains("…", error.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public void A_long_unknown_field_or_operator_is_truncated_when_echoed()
    {
        var huge = new string('x', 5_000);

        Assert.True(RefusedOn(One(huge, "in", "x"), "Filter.Conditions[0].Field").ErrorMessage.Length < 400);
        Assert.True(RefusedOn(One("tag", huge, "x"), "Filter.Conditions[0].Operator").ErrorMessage.Length < 400);
        Assert.True(RefusedOn(new SearchFilterInput(huge, [F("paused", "is", "true")]), "Filter.Match")
            .ErrorMessage.Length < 400);
    }

    [Fact]
    public void Errors_in_a_group_child_carry_the_group_path()
    {
        RefusedOn(
            AllOf(F("paused", "is", "true"), G("any", F("blocked", "is", "true"), F("tag", "in", "x"))),
            "Filter.Conditions[1].Group.Conditions[1].Values[0]");
    }

    [Fact]
    public void Every_error_is_reported_not_just_the_first()
    {
        var errors = Errors(AllOf(F("colour", "in", "x"), F("tag", "in", "y")));

        Assert.Contains(errors, e => e.PropertyName == "Filter.Conditions[0].Field");
        Assert.Contains(errors, e => e.PropertyName == "Filter.Conditions[1].Values[0]");
    }

    // ---- the handler ----------------------------------------------------------------------------------------

    [Fact]
    public async Task The_handler_puts_the_parsed_filter_on_the_criteria()
    {
        var repository = new FakeSearchReadRepository();
        var handler = new SearchRecordsQueryHandler(
            repository, new SearchHitNamer(repository, new FakeEntityNames(new()), new FakeUserNames(new())),
            new FacetNames().Namer, new FakeTimeProvider(DateTimeOffset.UnixEpoch));

        var result = await handler.Handle(
            Query(One("status", "notIn", "Projects:Cancelled")), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        var condition = Assert.IsType<SearchFieldCondition>(
            Assert.Single(repository.LastCriteria!.Filter!.Conditions));
        Assert.Equal<SearchValue>([new SearchStatusValue(SrmModule.Projects, "Cancelled")], condition.Values);
    }

    [Fact]
    public async Task The_handler_without_a_filter_leaves_the_criteria_unfiltered()
    {
        var repository = new FakeSearchReadRepository();
        var handler = new SearchRecordsQueryHandler(
            repository, new SearchHitNamer(repository, new FakeEntityNames(new()), new FakeUserNames(new())),
            new FacetNames().Namer, new FakeTimeProvider(DateTimeOffset.UnixEpoch));

        await handler.Handle(Query(null), CancellationToken.None);

        Assert.Null(repository.LastCriteria!.Filter);
    }

    [Fact]
    public async Task The_handler_refuses_an_invalid_filter_without_touching_the_database()
    {
        var repository = new FakeSearchReadRepository();
        var handler = new SearchRecordsQueryHandler(
            repository, new SearchHitNamer(repository, new FakeEntityNames(new()), new FakeUserNames(new())),
            new FacetNames().Namer, new FakeTimeProvider(DateTimeOffset.UnixEpoch));

        var result = await handler.Handle(
            new SearchRecordsQuery("water", null, null, [SrmModule.Partners], null, 1, 20,
                One("status", "in", "Partners:InProgress")),
            CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "Filter.Conditions[0].Values[0]");
        Assert.Equal(0, repository.SearchCalls);
        Assert.Empty(repository.Normalized);
    }

    // ---- the wire contract ----------------------------------------------------------------------------------

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    [Fact]
    public void The_spec_request_deserialises()
    {
        var request = JsonSerializer.Deserialize<SearchRecordsRequest>(
            """
            {
              "q": "water",
              "types": ["Partners", "Projects"],
              "filter": {
                "match": "all",
                "conditions": [
                  { "field": "status", "operator": "in", "values": ["Active", "Draft"] },
                  { "field": "paused", "operator": "is", "values": [true] },
                  { "group": { "match": "any", "conditions": [
                      { "field": "responsible", "operator": "in", "values": ["me"] }
                  ] } }
                ]
              },
              "sort": "relevance", "pageNumber": 1, "pageSize": 20
            }
            """, Web)!;

        var filter = request.Filter!;
        Assert.Equal("all", filter.Match);
        Assert.Equal(3, filter.Conditions!.Count);
        Assert.Equal("status", filter.Conditions[0]!.Field);
        Assert.Equal(JsonValueKind.True, filter.Conditions[1]!.Values![0].ValueKind);
        Assert.Equal("any", filter.Conditions[2]!.Group!.Match);
    }

    [Theory]
    [InlineData("""{ "filter": { "match": "all", "conditions": [], "op": "and" } }""")]
    [InlineData("""{ "filter": { "match": "all", "conditions": [ { "field": "tag", "operator": "in", "value": "x" } ] } }""")]
    public void The_filter_types_refuse_unknown_members(string json)
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<SearchRecordsRequest>(json, Web));
    }

    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
