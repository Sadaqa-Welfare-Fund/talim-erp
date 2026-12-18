using Ardalis.Result;
using Mediator;
using Talim.Erp.Notifications.Application.DTOs;

namespace Talim.Erp.Notifications.Application.Features.Preferences.Queries.GetNotificationPreferences;

/// <summary>
/// The caller's own channel preferences. No user parameter, for the same reason the inbox query has none.
/// </summary>
public sealed record GetNotificationPreferencesQuery
    : IRequest<Result<IReadOnlyCollection<NotificationPreferenceDto>>>;
