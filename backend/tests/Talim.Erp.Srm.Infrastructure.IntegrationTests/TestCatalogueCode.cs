namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Generates 3-letter catalogue codes for test seeds — QMA, QMB, … QZZ, then wraps — from a static counter.
/// <para>
/// The range is deliberate: ISO 3166-1 reserves QMA–QZZ for user assignment and ISO 4217 has no Q[M-Z] code,
/// so a generated code can never equal a real country or currency code. Every test database is migrated, and
/// migrations may seed real reference rows, so an ISO-looking code (AED, ALB, …) would collide with seeded
/// data on the unique <c>Code</c> index. The 364 codes wrap; that is safe because each test runs on its own
/// container, so codes only need to be unique within one test.
/// </para>
/// </summary>
internal static class TestCatalogueCode
{
    private const int RangeSize = 14 * 26; // QMA..QZZ

    private static int _n = -1;

    public static string Next()
    {
        var v = (int)((uint)System.Threading.Interlocked.Increment(ref _n) % RangeSize);
        Span<char> c = stackalloc char[3];
        c[0] = 'Q';
        c[1] = (char)('M' + v / 26);
        c[2] = (char)('A' + v % 26);
        return new string(c);
    }
}
