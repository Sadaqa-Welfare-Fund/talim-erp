namespace Talim.Erp.Notifications.Api.Endpoints.Preferences;

/// <summary>
/// Request payload for setting the caller's notification preference.
///
/// <para>
/// It carried a <c>UserId</c>, which made it possible for one client to silence another user's notifications.
/// The preference set is the caller's, and there is no field through which to say otherwise.
/// </para>
/// </summary>
public sealed class UpsertNotificationPreferenceRequest
{
    /// <summary>Notification channel name (e.g. Email, InApp).</summary>
    public string Channel { get; set; } = string.Empty;

    /// <summary>True to opt in; false to opt out.</summary>
    public bool IsEnabled { get; set; }
}
