namespace Talim.Erp.ApiContracts.Srm.Constants;

/// <summary>The <c>valueSource.kind</c> values of <c>GET /search/fields</c>: where a filter field's values come
/// from.</summary>
public static class SearchValueSourceKinds
{
    public const string Status = "status";
    public const string Enum = "enum";
    public const string Catalogue = "catalogue";
    public const string User = "user";
    public const string Entity = "entity";
    public const string Boolean = "boolean";
    public const string Date = "date";
}
