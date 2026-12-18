using Microsoft.EntityFrameworkCore;
using Talim.Erp.Srm.Application.Common.Search;
using Talim.Erp.Srm.Application.Common.Search.Filters;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Search;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests.Search;

/// <summary>
/// No database: every <see cref="SearchField"/> member has a compiler (spec §4.2), and every field × allowed operator
/// compiles to a tree Npgsql translates (<c>ToQueryString</c> needs a provider, not a connection).
/// </summary>
public sealed class SearchFilterCompilerCoverageTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

    public static TheoryData<string> Fields()
    {
        var data = new TheoryData<string>();
        foreach (var field in SearchField.List)
        {
            data.Add(field.Name);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Fields))]
    public void Every_field_has_a_compiler(string name) =>
        Assert.Contains(SearchField.FromName(name), SearchFilterCompiler.CompiledFields);

    [Fact]
    public void No_compiler_is_registered_for_something_that_is_not_a_field() =>
        Assert.Equal(SearchField.List.Count, SearchFilterCompiler.CompiledFields.Distinct().Count());

    [Theory]
    [MemberData(nameof(Fields))]
    public void Every_allowed_operator_translates(string name)
    {
        var field = SearchField.FromName(name);
        using var context = new SrmDbContext(new DbContextOptionsBuilder<SrmDbContext>()
            .UseNpgsql("Host=localhost;Database=unused").Options);

        foreach (var op in field.Operators)
        {
            foreach (var values in ValuesFor(field, op))
            {
                var filter = new SearchFilter(SearchMatch.All, [new SearchFieldCondition(field, op, values)]);
                var sql = context.SearchDocuments
                    .Where(SearchFilterCompiler.Compile(filter, context, Guid.NewGuid(), Now))
                    .ToQueryString();
                Assert.Contains("WHERE", sql);
            }
        }
    }

    private static IEnumerable<SearchValue[]> ValuesFor(SearchField field, SearchOperator op)
    {
        switch (op)
        {
            case SearchOperator.IsEmpty or SearchOperator.IsNotEmpty:
                yield return [];
                yield break;
            case SearchOperator.Is:
                yield return [new SearchBooleanValue(true)];
                yield return [new SearchBooleanValue(false)];
                yield break;
            case SearchOperator.Before or SearchOperator.After:
                yield return [new SearchDateValue(new DateOnly(2026, 6, 1))];
                yield break;
            case SearchOperator.Between:
                yield return [new SearchDateValue(new DateOnly(2026, 6, 1)), new SearchDateValue(new DateOnly(2026, 6, 2))];
                yield break;
        }

        yield return field.ValueKind switch
        {
            SearchValueKind.Status => [new SearchStatusValue(null, "Active"), new SearchStatusValue(Application.Common.SrmModule.Projects, "Draft")],
            SearchValueKind.Priority => [new SearchPriorityValue("High")],
            SearchValueKind.UserOrMe => [SearchMeValue.Instance, new SearchIdValue(Guid.NewGuid())],
            _ => [new SearchIdValue(Guid.NewGuid()), new SearchIdValue(Guid.NewGuid())],
        };
    }
}
