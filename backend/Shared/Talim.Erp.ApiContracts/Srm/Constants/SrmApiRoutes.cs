namespace Talim.Erp.ApiContracts.Srm.Constants;

/// <summary>
/// Routes that belong to the SRM module as a whole rather than to one of its aggregates.
/// </summary>
public static class SrmApiRoutes
{
    public const string Base = "/api/srm";

    /// <summary>
    /// Every module's statistics in one response. The name was reserved when the per-module endpoints were
    /// called <c>statistics</c>: "overview" carries the expectation of a page-level composite, and spending it
    /// on a single module would have left this one without a name that was not a near-duplicate.
    /// <para>
    /// <c>?modules=</c> selects which members to include and, more to the point, which to query — an unrequested
    /// module is never asked. Omitting it returns everything the caller may read.
    /// </para>
    /// </summary>
    public const string Overview = $"{Base}/overview";

    /// <summary>The current user's personal dashboard — their own tasks and projects. Sibling of
    /// <see cref="Overview"/>, which is system-wide.</summary>
    public const string MeOverview = $"{Base}/me/overview";

    /// <summary>The current user's calendar: their own tasks (by due date) and the projects and campaigns they
    /// manage (by end date), inside a half-open <c>[from, to)</c> window of at most 62 days.</summary>
    public const string MeCalendar = $"{Base}/me/calendar";
}
