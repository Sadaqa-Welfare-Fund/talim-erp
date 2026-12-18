namespace Talim.Erp.ApiContracts.Srm.Constants;

/// <summary>Centralized API route constants for documents.
/// <para>
/// <c>Content</c> is a sub-resource of the document rather than a route of its own, and it is addressed by the
/// <em>document's</em> id — never by a storage path. That is what makes path traversal impossible here rather
/// than merely guarded against: there is no client-supplied path to parse on the way back, so there is nothing
/// to defend. A storage key appears in no route, no response and no client.
/// </para>
/// <para>
/// There is no <c>Get</c> for the metadata alone: the list returns a document whole, so a single-read route
/// would be a second way to read what the list already carries. If a document ever grows something the list
/// should not pay for, adding it is additive.
/// </para></summary>
public static class DocumentApiRoutes
{
    public const string Base = "/api/documents";
    public const string Create = Base;
    public const string List = Base;

    /// <summary>How many documents there are, of what type and format, attached to what, and how much they
    /// weigh — plus how many have been deleted. A sibling of <see cref="List"/>, not a variant of it: statistics
    /// describe the module's whole set and take no parameters.</summary>
    public const string Statistics = $"{Base}/statistics";

    /// <summary>The id segments are constrained to a Guid so a literal sibling under <see cref="Base"/> — such as
    /// <see cref="Statistics"/> — can never be routed here as an id. Literal segments already outrank route
    /// parameters in ASP.NET Core, so this changes no behaviour today; it moves the guarantee into the template.
    /// Nothing here builds a URL by substituting into a template, and there is no <c>Get</c> route to substitute
    /// into.</summary>
    public const string Update = $"{Base}/{{id:guid}}";
    public const string Delete = $"{Base}/{{id:guid}}";
    public const string Content = $"{Base}/{{id:guid}}/content";
}
