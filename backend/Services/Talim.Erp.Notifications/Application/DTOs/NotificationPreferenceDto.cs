namespace Talim.Erp.Notifications.Application.DTOs;

/// <summary>
/// One channel and whether the caller wants notifications on it.
///
/// <para>
/// Every channel is reported, whether or not the user has ever set it. A preferences screen that only listed
/// the channels somebody had already touched would show an empty list to everyone who has never opened it —
/// and the dispatcher treats an absent row as enabled, so "absent" is a real state with a real meaning rather
/// than missing data.
/// </para>
/// </summary>
public sealed record NotificationPreferenceDto(string Channel, bool IsEnabled);
