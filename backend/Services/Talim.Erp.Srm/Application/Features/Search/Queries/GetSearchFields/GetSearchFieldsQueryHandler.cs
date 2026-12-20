using Ardalis.Result;
using Ardalis.SmartEnum;
using Mediator;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Search;
using Talim.Erp.Srm.Application.Common.Search.Filters;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Search.Queries.GetSearchFields;

/// <summary>
/// Describes the field registry (<see cref="SearchField"/>) and the statuses per type
/// (<see cref="SearchStatusCatalog"/>). Everything it reads is static, so the answer is built once and shared.
/// <para>Catalogue keys are the route segment under <c>/api/srm/catalogues/</c> the frontend lists ids from
/// (a test ties each key to a catalogue route).</para>
/// </summary>
public sealed class GetSearchFieldsQueryHandler : IRequestHandler<GetSearchFieldsQuery, Result<SearchFieldsResult>>
{
    /// <summary>The catalogue each type's <c>recordType</c> ids come from.</summary>
    private static readonly IReadOnlyDictionary<SrmModule, string> RecordTypeCatalogues =
        new Dictionary<SrmModule, string>
        {
            [SrmModule.Partners] = "partner-types",
            [SrmModule.Campaigns] = "campaign-types",
            [SrmModule.Projects] = "project-types",
            [SrmModule.Tasks] = "task-types",
            [SrmModule.Documents] = "document-types",
        };

    private static readonly Lazy<SearchFieldsResult> Described = new(Describe);

    public ValueTask<Result<SearchFieldsResult>> Handle(
        GetSearchFieldsQuery request, CancellationToken cancellationToken) =>
        ValueTask.FromResult(Result<SearchFieldsResult>.Success(Described.Value));

    private static SearchFieldsResult Describe() => new(
        [
            .. SmartEnum<SearchField>.List.OrderBy(f => f.Value).Select(field => new SearchFieldDescriptorDto(
                field.Name,
                [.. field.Operators.Select(op => op.WireName())],
                [.. Ordered(field.ApplicableTypes).Select(t => t.Name)],
                SourceOf(field),
                AncestorTypeOf(field) is not null)),
        ],
        [
            .. SearchStatusCatalog.Statuses.OrderBy(pair => pair.Key.Value).Select(pair => new SearchTypeStatusesDto(
                pair.Key.Name, [.. pair.Value.Select(ToDto)])),
        ]);

    private static SearchValueSourceDto SourceOf(SearchField field) => field.ValueKind switch
    {
        SearchValueKind.Status => new SearchValueSourceDto(SearchValueSourceKinds.Status),
        SearchValueKind.Priority => new SearchValueSourceDto(SearchValueSourceKinds.Enum, Values: [.. SearchPriorityCatalog.Priorities.Select(ToDto)]),
        SearchValueKind.UserOrMe => new SearchValueSourceDto(SearchValueSourceKinds.User, AllowsMe: true),
        SearchValueKind.Boolean => new SearchValueSourceDto(SearchValueSourceKinds.Boolean),
        SearchValueKind.Date => new SearchValueSourceDto(SearchValueSourceKinds.Date),
        SearchValueKind.Id => IdSourceOf(field),
        _ => throw new InvalidOperationException($"No value source for the '{field.Name}' field."),
    };

    private static SearchValueSourceDto IdSourceOf(SearchField field)
    {
        if (AncestorTypeOf(field) is { } ancestor)
        {
            return new SearchValueSourceDto(SearchValueSourceKinds.Entity, EntityType: ancestor.Name);
        }

        if (field == SearchField.Tag)
        {
            return new SearchValueSourceDto(SearchValueSourceKinds.Catalogue, Catalogue: "tags");
        }

        if (field == SearchField.Country)
        {
            return new SearchValueSourceDto(SearchValueSourceKinds.Catalogue, Catalogue: "countries");
        }

        if (field == SearchField.RecordType)
        {
            return new SearchValueSourceDto(
                SearchValueSourceKinds.Catalogue,
                Catalogues:
                [
                    .. Ordered(field.ApplicableTypes)
                        .Select(t => new SearchTypeCatalogueDto(t.Name, RecordTypeCatalogues[t])),
                ]);
        }

        throw new InvalidOperationException($"No value source for the '{field.Name}' field.");
    }

    /// <summary>Types in <see cref="SrmModule"/> order, as everywhere else on this endpoint.</summary>
    private static IEnumerable<SrmModule> Ordered(IEnumerable<SrmModule> types) => types.OrderBy(t => t.Value);

    /// <summary>The ancestry fields: a value is a record of this type and the field matches anything under it.
    /// </summary>
    private static SrmModule? AncestorTypeOf(SearchField field) =>
        field == SearchField.Partner ? SrmModule.Partners
        : field == SearchField.Campaign ? SrmModule.Campaigns
        : field == SearchField.Project ? SrmModule.Projects
        : null;

    private static SearchEnumValueDto ToDto(SearchNamedValue value) => new(value.Name, value.DisplayName);
}
