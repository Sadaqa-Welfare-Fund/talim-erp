namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Every test database is migrated, and a migration may seed real ISO 3166 / ISO 4217 reference rows. A test
/// code must therefore never be a real code, or a test's insert collides with seeded data on the unique
/// <c>Code</c> index — intermittently, depending on how far the shared counter has advanced.
/// </summary>
public class TestCatalogueCodeTests
{
    [Fact]
    public void Codes_stay_inside_the_user_assigned_range_QMA_to_QZZ()
    {
        // Enough draws to wrap the 364-code range more than once.
        var codes = Enumerable.Range(0, 1000).Select(_ => TestCatalogueCode.Next()).ToList();

        Assert.All(codes, code =>
        {
            Assert.Equal(3, code.Length);
            Assert.Equal('Q', code[0]);
            Assert.InRange(code[1], 'M', 'Z');
            Assert.InRange(code[2], 'A', 'Z');
        });
    }

    [Fact]
    public void Consecutive_codes_are_distinct_across_the_whole_range()
    {
        var codes = Enumerable.Range(0, 364).Select(_ => TestCatalogueCode.Next()).ToList();

        Assert.Equal(364, codes.Distinct().Count());
    }
}
