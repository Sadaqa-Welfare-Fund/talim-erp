namespace Talim.Erp.ApiContracts.Srm.Constants;

/// <summary>Routes of SRM global search. Read-only: both endpoints read the <c>SearchDocuments</c> projection.
/// </summary>
public static class SearchApiRoutes
{
    public const string Base = $"{SrmApiRoutes.Base}/search";

    /// <summary><c>POST</c>: one paged list across the selected types, with a type facet. A POST because change 4
    /// puts a filter tree in the body; it is still a read (idempotent, safe to retry).</summary>
    public const string Search = Base;

    /// <summary><c>GET ?q=&amp;perType=</c>: the palette's top hits per type, plus a count per type.</summary>
    public const string Quick = $"{Base}/quick";

    /// <summary><c>GET</c>: the filter field registry (fields, operators, applicable types, value sources) and the
    /// statuses per type. Static; identical for every caller.</summary>
    public const string Fields = $"{Base}/fields";
}
