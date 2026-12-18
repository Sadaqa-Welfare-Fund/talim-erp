namespace Talim.Erp.Srm.Application.Common.Search.Filters;

/// <summary>Caps caller text echoed into a filter error message, so a huge value cannot inflate the 400 body.</summary>
public static class SearchFilterEcho
{
    /// <summary>The most characters of a raw value an error message repeats.</summary>
    public const int MaxLength = 64;

    /// <summary><paramref name="raw"/> as is when short, otherwise its first <see cref="MaxLength"/> characters and
    /// an ellipsis.</summary>
    public static string Echo(string raw) => raw.Length <= MaxLength ? raw : string.Concat(raw.AsSpan(0, MaxLength), "…");
}
