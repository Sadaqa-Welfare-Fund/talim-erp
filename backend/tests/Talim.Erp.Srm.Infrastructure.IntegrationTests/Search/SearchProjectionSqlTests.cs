using System.Reflection;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Infrastructure.Search;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests.Search;

/// <summary>
/// The projection SQL's static contract, without a database: EF runs <c>string.Format</c> over raw SQL, so a brace
/// anywhere in a constant would throw at runtime; every searchable module needs both its statements; and the lock
/// fold must read the whole id, not only its time-ordered leading bytes.
/// </summary>
public sealed class SearchProjectionSqlTests
{
    private static IReadOnlyList<(string Name, string Sql)> Constants() =>
        typeof(SearchProjectionSql)
            .GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            .Where(f => f is { IsLiteral: true } && f.FieldType == typeof(string))
            .Select(f => (f.Name, (string)f.GetRawConstantValue()!))
            .ToList();

    [Fact]
    public void No_constant_contains_braces()
    {
        var constants = Constants();

        // 7 upserts + 7 deletes + the lock statement, at least.
        Assert.True(constants.Count >= 15, $"Expected at least 15 SQL constants, found {constants.Count}.");
        Assert.All(constants, c =>
            Assert.False(c.Sql.Contains('{') || c.Sql.Contains('}'), $"{c.Name} contains a brace."));
        Assert.All(SearchProjectionSql.ByType.Values, pair =>
        {
            Assert.DoesNotContain('{', pair.Upsert + pair.Delete);
            Assert.DoesNotContain('}', pair.Upsert + pair.Delete);
        });
    }

    [Fact]
    public void Every_SrmModule_member_has_upsert_and_delete()
    {
        Assert.Equal(
            SrmModule.List.OrderBy(m => m.Value),
            SearchProjectionSql.ByType.Keys.OrderBy(m => m.Value));

        Assert.All(SearchProjectionSql.ByType, entry =>
        {
            var (upsert, delete) = entry.Value;
            Assert.StartsWith("INSERT INTO \"SearchDocuments\"", upsert.TrimStart());
            Assert.Contains("@ids", upsert);
            Assert.Contains($"'{entry.Key.Name}'", upsert);
            Assert.StartsWith("DELETE FROM \"SearchDocuments\"", delete.TrimStart());
            Assert.Contains("@ids", delete);
            Assert.Contains($"'{entry.Key.Name}'", delete);
        });
    }

    [Fact]
    public void Generated_columns_are_never_written()
    {
        Assert.All(SearchProjectionSql.ByType.Values, pair =>
        {
            Assert.DoesNotContain("TitleNorm", pair.Upsert);
            Assert.DoesNotContain("TextNorm", pair.Upsert);
        });
    }

    [Fact]
    public void Fold_uses_all_sixteen_bytes()
    {
        var bytes = Guid.NewGuid().ToByteArray();
        var first = new Guid(bytes);
        bytes[15] ^= 0x01;
        var second = new Guid(bytes);

        Assert.NotEqual(SearchKeyLock.Fold(first), SearchKeyLock.Fold(second));
    }

    [Fact]
    public void Fold_changes_with_every_word()
    {
        for (var i = 0; i < 16; i++)
        {
            var bytes = new byte[16];
            var baseline = SearchKeyLock.Fold(new Guid(bytes));
            bytes[i] = 0x80;

            Assert.NotEqual(baseline, SearchKeyLock.Fold(new Guid(bytes)));
        }
    }
}
