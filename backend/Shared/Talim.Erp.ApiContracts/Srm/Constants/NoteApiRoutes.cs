namespace Talim.Erp.ApiContracts.Srm.Constants;

/// <summary>Centralized API route constants for notes.
/// <para>
/// There is no <c>Get</c>, and the absence is deliberate rather than pending: a note is a body, an author, one
/// reference and its timestamps, and <c>List</c> returns every one of them, so a single-read route would be a
/// second way to read what the list already carries whole. If a note ever grows, adding it is additive.
/// </para>
/// <para>
/// <c>Delete</c> is the first DELETE verb in SRM — every other aggregate cancels, archives or deactivates. It
/// is honest here: the note does leave every read. What it does not do is destroy the row.
/// </para></summary>
public static class NoteApiRoutes
{
    public const string Base = "/api/notes";
    public const string Create = Base;
    public const string List = Base;

    /// <summary>How many notes there are and what kinds of thing they were written against, plus how many have
    /// been retracted. A sibling of <see cref="List"/>, not a variant of it — statistics describe the module's
    /// whole set and take no parameters.</summary>
    public const string Statistics = $"{Base}/statistics";

    /// <summary>The id segment is constrained to a Guid so a literal sibling under <see cref="Base"/> — such as
    /// <see cref="Statistics"/> — can never be routed here as an id. Literal segments already outrank route
    /// parameters in ASP.NET Core, so this changes no behaviour today; it moves the guarantee into the template.
    /// Unlike the other SRM modules there is nothing here that builds a URL by substituting into a template,
    /// because there is no <c>Get</c> route to substitute into.</summary>
    public const string Delete = $"{Base}/{{id:guid}}";
}
