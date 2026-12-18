namespace Talim.Erp.ApiContracts.Notifications.Constants;

/// <summary>
/// Centralized route constants for the Notifications module.
///
/// <para>
/// <strong>No route names a user.</strong> The inbox, the two mark-read routes and the preference reads all
/// act on the authenticated caller, and there is deliberately no <c>{userId}</c> segment anywhere for a client
/// to substitute. That is the security control rather than a style choice: the reference implementation this
/// module was modelled on takes the recipient from the route on its list and from the body on its mark-read,
/// so a caller who knows a colleague's id can read and clear that colleague's inbox. A route that cannot
/// express another user cannot serve one.
/// </para>
/// </summary>
public static class NotificationApiRoutes
{
    public const string Base = "/api/notifications";

    /// <summary>Queue a notification. Not caller-scoped — this one names its recipient, because it is how one
    /// part of the system asks to notify another person.</summary>
    public const string Queue = Base;

    /// <summary>The caller's inbox: paged, newest first, in-app only, with the unread count beside it.</summary>
    public const string Inbox = Base;

    public const string MarkRead = $"{Base}/{{id:guid}}/read";

    public const string MarkAllRead = $"{Base}/read-all";

    public const string Preferences = $"{Base}/preferences";
}
