namespace Talim.Erp.ApiContracts.Srm.Constants;

/// <summary>Centralized API route constants for the Contact module. Shared by backend endpoints and clients.</summary>
public static class ContactApiRoutes
{
    public const string Base = "/api/contacts";
    public const string Create = Base;

    /// <summary>The id segment is constrained to a Guid so a literal sibling under <see cref="Base"/> — such as
    /// <see cref="Statistics"/> — can never be routed here as an id. Literal segments already outrank route
    /// parameters in ASP.NET Core, so this changes no behaviour today; it moves the guarantee into the template,
    /// where it is visible. Build a contact URL from <see cref="Base"/> and the id, never by substituting into
    /// this template — the constraint makes a placeholder replace match nothing.</summary>
    public const string Get = $"{Base}/{{id:guid}}";
    public const string List = Base;
    public const string Update = $"{Base}/{{id:guid}}";

    /// <summary>The contact counts behind the list header: the directory totals, the linkage and reachability
    /// scalars, three partitions and the language tally. A sibling of <see cref="List"/>, not a variant of it —
    /// statistics describe the module's whole set and take no parameters.</summary>
    public const string Statistics = $"{Base}/statistics";

    /// <summary>Activeness is a two-state flag, so it moves through its own endpoint rather than travelling as a
    /// field on <see cref="Update"/>, where a flag echoed back from a read and never touched would revive a
    /// deactivated contact by accident. Mirrors the Supplier set-active shape.</summary>
    public const string SetActive = $"{Base}/{{id:guid}}/active";

    /// <summary>The contact's tag set, replaced whole. Its own endpoint so the details tags card never resends the
    /// profile through <see cref="Update"/>, whose full replace would clear any field the echo got wrong.</summary>
    public const string SetTags = $"{Base}/{{id:guid}}/tags";

    /// <summary>The contact's activity log — a paged, newest-first timeline of the domain events it raised.</summary>
    public const string Activity = $"{Base}/{{id:guid}}/activity";
}
