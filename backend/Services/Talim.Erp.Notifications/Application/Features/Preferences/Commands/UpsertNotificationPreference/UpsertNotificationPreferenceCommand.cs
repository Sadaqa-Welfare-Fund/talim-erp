using Ardalis.Result;
using Talim.Erp.Notifications.Domain.Enums;
using Talim.Erp.SharedKernel.Behaviors;
using Mediator;

namespace Talim.Erp.Notifications.Application.Features.Preferences.Commands.UpsertNotificationPreference;

/// <summary>
/// Sets the <em>caller's</em> opt-in state for a notification channel.
///
/// <para>
/// Carried a <c>UserId</c> until the inbox was built, which meant a client could name anybody. That is a worse
/// hole than the read side's: reading somebody's notifications exposes their mail, while writing their
/// preferences <strong>silences</strong> them — one user could turn off another's alerts, and nothing about the
/// system would look wrong afterwards. The recipient now comes from <c>ICurrentUserContext</c>, so there is
/// nothing to name.
/// </para>
/// </summary>
/// <param name="Channel">Notification channel.</param>
/// <param name="IsEnabled">True to enable, false to opt out.</param>
public sealed record UpsertNotificationPreferenceCommand(
    NotificationChannel Channel,
    bool IsEnabled) : IRequest<Result>, ITransactional;
