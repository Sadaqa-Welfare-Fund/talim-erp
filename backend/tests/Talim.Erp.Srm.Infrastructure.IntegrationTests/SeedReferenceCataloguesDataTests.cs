using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Currencies.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Aggregates;
using Seed = Talim.Erp.Srm.Infrastructure.Persistence.Migrations.SeedReferenceCatalogues;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The seed's arrays are raw literals that bypass the aggregates' factories, so the rules those factories
/// enforce — three ASCII letters for a code, a bounded name — are checked here instead. A duplicate inside an
/// array would not fail the migration (ON CONFLICT swallows it) but would silently drop a row, so uniqueness is
/// pinned too.
/// </summary>
public class SeedReferenceCataloguesDataTests
{
    [Fact]
    public void The_catalogue_sizes_are_the_agreed_scope()
    {
        Assert.Equal(195, Seed.Countries.Count);
        Assert.Equal(153, Seed.Currencies.Count);
        Assert.Equal(73, Seed.Languages.Count);
    }

    [Fact]
    public void Every_code_is_three_uppercase_ascii_letters_and_unique()
    {
        foreach (var rows in new[] { Seed.Countries, Seed.Currencies })
        {
            Assert.All(rows, r => Assert.Matches("^[A-Z]{3}$", r.Code));
            Assert.Equal(rows.Count, rows.Select(r => r.Code).Distinct(StringComparer.Ordinal).Count());
        }
    }

    [Fact]
    public void Every_name_is_unique_case_insensitively_within_its_catalogue()
    {
        Assert.Equal(Seed.Countries.Count, Seed.Countries.Select(r => r.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(Seed.Currencies.Count, Seed.Currencies.Select(r => r.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(Seed.Languages.Count, Seed.Languages.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void Every_name_fits_its_column_and_is_trimmed()
    {
        Assert.All(Seed.Countries, r => AssertName(r.Name, Country.MaxNameLength));
        Assert.All(Seed.Currencies, r => AssertName(r.Name, Currency.MaxNameLength));
        Assert.All(Seed.Languages, n => AssertName(n, Language.MaxNameLength));
    }

    private static void AssertName(string name, int max)
    {
        Assert.False(string.IsNullOrWhiteSpace(name));
        Assert.Equal(name.Trim(), name);
        Assert.InRange(name.Length, 1, max);
    }
}
