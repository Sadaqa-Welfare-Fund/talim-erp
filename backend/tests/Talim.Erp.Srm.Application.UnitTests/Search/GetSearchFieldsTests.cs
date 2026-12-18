using System.Reflection;
using System.Text.Json;
using Ardalis.Result;
using Ardalis.SmartEnum;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Api.Endpoints.Search;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Search;
using Talim.Erp.Srm.Application.Common.Search.Filters;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Search.Queries.GetSearchFields;
using Talim.Erp.Srm.Domain.Projects.Enums;

namespace Talim.Erp.Srm.Application.UnitTests.Search;

/// <summary>
/// <c>GET /search/fields</c> (spec §4.4): every <see cref="SearchField"/> with its operators, applicable types and
/// value source; the statuses per type with display names; identical on every call; and the endpoint's mapping.
/// </summary>
public class GetSearchFieldsTests
{
    private static async Task<SearchFieldsResult> FieldsAsync()
    {
        var result = await new GetSearchFieldsQueryHandler().Handle(new GetSearchFieldsQuery(), CancellationToken.None);
        Assert.Equal(ResultStatus.Ok, result.Status);
        return result.Value;
    }

    [Fact]
    public async Task Every_field_is_listed_in_registry_order_with_its_operators_and_applicable_types()
    {
        var fields = (await FieldsAsync()).Fields;

        Assert.Equal(SmartEnum<SearchField>.List.OrderBy(f => f.Value).Select(f => f.Name), fields.Select(f => f.Name));
        foreach (var field in SmartEnum<SearchField>.List)
        {
            var described = Assert.Single(fields, f => f.Name == field.Name);
            Assert.Equal(field.Operators.Select(o => o.WireName()), described.Operators);
            Assert.Equal(field.ApplicableTypes.OrderBy(t => t.Value).Select(t => t.Name), described.ApplicableTypes);
        }
    }

    [Fact]
    public async Task Each_value_source_follows_the_fields_value_kind()
    {
        var fields = (await FieldsAsync()).Fields.ToDictionary(f => f.Name);

        foreach (var field in SmartEnum<SearchField>.List)
        {
            var source = fields[field.Name].ValueSource;
            var expected = field.ValueKind switch
            {
                SearchValueKind.Status => SearchValueSourceKinds.Status,
                SearchValueKind.Priority => SearchValueSourceKinds.Enum,
                SearchValueKind.UserOrMe => SearchValueSourceKinds.User,
                SearchValueKind.Boolean => SearchValueSourceKinds.Boolean,
                SearchValueKind.Date => SearchValueSourceKinds.Date,
                SearchValueKind.Id => field == SearchField.Partner || field == SearchField.Campaign
                                      || field == SearchField.Project
                    ? SearchValueSourceKinds.Entity
                    : SearchValueSourceKinds.Catalogue,
                _ => throw new InvalidOperationException(field.Name),
            };
            Assert.Equal(expected, source.Kind);
            Assert.Equal(field.ValueKind == SearchValueKind.UserOrMe, source.AllowsMe);
        }

        Assert.Equal("tags", fields["tag"].ValueSource.Catalogue);
        Assert.Equal("countries", fields["country"].ValueSource.Catalogue);
        Assert.Equal("Partners", fields["partner"].ValueSource.EntityType);
        Assert.Equal("Campaigns", fields["campaign"].ValueSource.EntityType);
        Assert.Equal("Projects", fields["project"].ValueSource.EntityType);
        Assert.Equal(
            SmartEnum<ProjectPriority>.List.OrderBy(p => p.Value).Select(p => new SearchEnumValueDto(p.Name, p.DisplayName)),
            fields["priority"].ValueSource.Values!);
    }

    [Fact]
    public async Task Record_type_names_one_catalogue_per_applicable_type()
    {
        var recordType = Assert.Single((await FieldsAsync()).Fields, f => f.Name == SearchField.RecordType.Name);

        Assert.Equal(SearchValueSourceKinds.Catalogue, recordType.ValueSource.Kind);
        Assert.Null(recordType.ValueSource.Catalogue);
        Assert.Equal(
            [
                new SearchTypeCatalogueDto("Campaigns", "campaign-types"),
                new SearchTypeCatalogueDto("Partners", "partner-types"),
                new SearchTypeCatalogueDto("Projects", "project-types"),
                new SearchTypeCatalogueDto("Tasks", "task-types"),
                new SearchTypeCatalogueDto("Documents", "document-types"),
            ],
            recordType.ValueSource.Catalogues!);
        Assert.Equal(recordType.ApplicableTypes, recordType.ValueSource.Catalogues!.Select(c => c.EntityType));
    }

    [Fact]
    public async Task Every_catalogue_key_is_a_catalogue_route()
    {
        var routes = typeof(CatalogueApiRoutes)
            .GetNestedTypes()
            .Select(t => t.GetField("Base", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as string)
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);

        var keys = (await FieldsAsync()).Fields
            .SelectMany(f => (f.ValueSource.Catalogues?.Select(c => c.Catalogue) ?? [])
                .Concat(f.ValueSource.Catalogue is { } single ? [single] : []))
            .ToList();

        Assert.NotEmpty(keys);
        Assert.All(keys, key => Assert.Contains($"{CatalogueApiRoutes.List}/{key}", routes));
    }

    [Fact]
    public void The_value_source_kinds_are_the_documented_wire_strings()
    {
        Assert.Equal(
            ["status", "enum", "catalogue", "user", "entity", "boolean", "date"],
            new[]
            {
                SearchValueSourceKinds.Status, SearchValueSourceKinds.Enum, SearchValueSourceKinds.Catalogue,
                SearchValueSourceKinds.User, SearchValueSourceKinds.Entity, SearchValueSourceKinds.Boolean,
                SearchValueSourceKinds.Date,
            });
    }

    [Fact]
    public async Task Only_partner_campaign_and_project_are_ancestry_fields()
    {
        var fields = (await FieldsAsync()).Fields;

        Assert.Equal(["partner", "campaign", "project"], fields.Where(f => f.IsAncestry).Select(f => f.Name));
    }

    [Fact]
    public async Task Statuses_are_listed_per_type_with_display_names()
    {
        var statuses = (await FieldsAsync()).Statuses;

        Assert.Equal(
            SearchStatusCatalog.ByType.Keys.OrderBy(t => t.Value).Select(t => t.Name),
            statuses.Select(s => s.EntityType));
        foreach (var (type, names) in SearchStatusCatalog.ByType)
        {
            var listed = Assert.Single(statuses, s => s.EntityType == type.Name);
            Assert.Equal(names, listed.Statuses.Select(s => s.Key));
            Assert.All(listed.Statuses, s => Assert.Equal(SearchStatusCatalog.DisplayName(type, s.Key), s.DisplayName));
        }

        var projects = Assert.Single(statuses, s => s.EntityType == "Projects");
        Assert.Contains(new SearchEnumValueDto("InProgress", "In Progress"), projects.Statuses);
        Assert.DoesNotContain(statuses, s => s.EntityType is "Notes" or "Documents");
    }

    [Fact]
    public async Task The_answer_is_identical_on_every_call()
    {
        var first = JsonSerializer.Serialize(await FieldsAsync());
        var second = JsonSerializer.Serialize(await FieldsAsync());

        Assert.Equal(first, second);
    }

    [Fact]
    public async Task The_endpoint_maps_the_registry_onto_the_wire_contract()
    {
        var expected = await FieldsAsync();
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(It.IsAny<GetSearchFieldsQuery>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.FromResult(Result<SearchFieldsResult>.Success(expected)));

        var endpoint = Factory.Create<GetSearchFieldsEndpoint>(mediator.Object);
        var result = await endpoint.ExecuteAsync(CancellationToken.None);

        var body = Assert.IsType<Ok<SearchFieldsResponse>>(result.Result).Value!;
        Assert.Equal(expected.Fields.Select(f => f.Name), body.Fields.Select(f => f.Name));

        var recordType = Assert.Single(body.Fields, f => f.Name == "recordType");
        Assert.Equal(["in", "notIn"], recordType.Operators);
        Assert.Equal(
            new SearchTypeCatalogueResponse("Campaigns", "campaign-types"), recordType.ValueSource.Catalogues![0]);

        var responsible = Assert.Single(body.Fields, f => f.Name == "responsible");
        Assert.Equal(new SearchValueSourceResponse(SearchValueSourceKinds.User, null, null, null, null, true), responsible.ValueSource);

        var priority = Assert.Single(body.Fields, f => f.Name == "priority");
        Assert.Contains(new SearchEnumValueResponse("Urgent", "Urgent"), priority.ValueSource.Values!);

        Assert.True(Assert.Single(body.Fields, f => f.Name == "partner").IsAncestry);
        Assert.Equal(
            expected.Statuses.Select(s => (s.EntityType, s.Statuses.Count)),
            body.Statuses.Select(s => (s.EntityType, s.Statuses.Count)));
        Assert.Contains(
            new SearchEnumValueResponse("InProgress", "In Progress"),
            Assert.Single(body.Statuses, s => s.EntityType == "Projects").Statuses);
    }

    [Fact]
    public void The_status_facet_is_absent_from_the_wire_when_null()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        var without = JsonSerializer.Serialize(new SearchFacetsResponse([], null, [], [], []), options);
        var with = JsonSerializer.Serialize(
            new SearchFacetsResponse([], [new SearchStatusFacetResponse("Active", "Active", 1)], [], [], []), options);

        Assert.Equal("""{"types":[],"tags":[],"countries":[],"responsible":[]}""", without);
        Assert.Contains("\"status\":[{\"key\":\"Active\",\"displayName\":\"Active\",\"count\":1}]", with, StringComparison.Ordinal);
    }
}
