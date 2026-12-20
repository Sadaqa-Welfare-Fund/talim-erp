using Ardalis.Result;
using Mediator;
using Talim.Erp.Notifications.Application.Contracts.Persistence;
using Talim.Erp.Notifications.Application.DTOs;
using Talim.Erp.Notifications.Domain.Enums;
using Talim.Erp.SharedKernel.Identity;

namespace Talim.Erp.Notifications.Application.Features.Preferences.Queries.GetNotificationPreferences;

/// <summary>
/// Reports every channel with its current state, filling in the ones the caller has never set.
///
/// <para>
/// The default is <b>enabled</b>, and that is not a guess — it is what
/// <c>NotificationDispatcher</c> does with an absent row: it looks the preference up, and dispatches unless it
/// finds one that is explicitly disabled. A screen that reported "unset" would be describing the database
/// rather than the behaviour.
/// </para>
/// </summary>
public sealed class GetNotificationPreferencesQueryHandler(
    INotificationPreferenceRepository preferenceRepository,
    ICurrentUserContext currentUser)
    : IRequestHandler<GetNotificationPreferencesQuery, Result<IReadOnlyCollection<NotificationPreferenceDto>>>
{
    /// <summary>What <c>NotificationDispatcher</c> does with an absent row: it dispatches.</summary>
    private const bool DefaultIsEnabled = true;

    private readonly INotificationPreferenceRepository _preferenceRepository = preferenceRepository;
    private readonly ICurrentUserContext _currentUser = currentUser;

    public async ValueTask<Result<IReadOnlyCollection<NotificationPreferenceDto>>> Handle(
        GetNotificationPreferencesQuery request, CancellationToken cancellationToken)
    {
        if (_currentUser.LocalUserId is not { } localUserId)
        {
            // No stored preferences to contradict the defaults, so report the defaults.
            return Result.Success(AllEnabled());
        }

        // The whole set in one query. This read used to walk NotificationChannel.List and await a lookup per
        // channel, which is a round trip each for rows a single UserId predicate returns together — and the
        // unique (UserId, Channel) index serves that predicate on its leading column.
        var storedPreferences = await _preferenceRepository.ListByUserAsync(localUserId, cancellationToken);

        // Keyed by channel name, which is what the DTO reports. The dictionary cannot collide: (UserId,
        // Channel) is unique in storage, so a user has at most one row per channel.
        var storedByChannel = storedPreferences.ToDictionary(
            preference => preference.Channel.Name,
            preference => preference.IsEnabled,
            StringComparer.Ordinal);

        IReadOnlyCollection<NotificationPreferenceDto> preferences =
            [.. NotificationChannel.List.Select(channel =>
                new NotificationPreferenceDto(
                    channel.Name,
                    // Absent means enabled — the dispatcher's own rule, restated here rather than inferred by
                    // a client. A channel the user has never touched is reported, not omitted.
                    storedByChannel.TryGetValue(channel.Name, out var isEnabled) ? isEnabled : DefaultIsEnabled))];

        return Result.Success(preferences);
    }

    private static IReadOnlyCollection<NotificationPreferenceDto> AllEnabled() =>
        [.. NotificationChannel.List.Select(channel =>
            new NotificationPreferenceDto(channel.Name, DefaultIsEnabled))];
}
