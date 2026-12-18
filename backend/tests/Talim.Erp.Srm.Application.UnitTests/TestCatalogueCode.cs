namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>Generates unique 3-letter catalogue codes (ISO-style) for test seeds — AAA, AAB, … from a static
/// counter, so codes never collide within a fresh test database.</summary>
internal static class TestCatalogueCode
{
    private static int _n;

    public static string Next()
    {
        var v = System.Threading.Interlocked.Increment(ref _n);
        Span<char> c = stackalloc char[3];
        c[0] = (char)('A' + (v / 676) % 26);
        c[1] = (char)('A' + (v / 26) % 26);
        c[2] = (char)('A' + v % 26);
        return new string(c);
    }
}
