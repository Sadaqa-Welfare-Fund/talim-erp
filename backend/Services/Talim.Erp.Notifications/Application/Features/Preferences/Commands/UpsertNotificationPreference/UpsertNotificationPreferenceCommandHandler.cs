using Ardalis.Result;
using Talim.Erp.Notifications.Application.Contracts.Persistence;
using Talim.Erp.Notifications.Domain.Aggregates;
using Mediator;
using Talim.Erp.SharedKernel.Identity;

namespace Talim.Erp.Notifications.Application.Features.Preferences.Commands.UpsertNotificationPreference;

public sealed class UpsertNotificationPreferenceCommandHandler(
    INotificationPreferenceRepository preferenceRepository,
    ICurrentUserContext currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<UpsertNotificationPreferenceCommand, Result>
{
    private readonly INotificationPreferenceRepository _preferenceRepository = preferenceRepository;
    private readonly ICurrentUserContext _currentUser = currentUser;
    private readonly TimeProvider _timeProvider = timeProvider;

    public async ValueTask<Result> Handle(UpsertNotificationPreferenceCommand request, CancellationToken cancellationToken)
    {
        // Unlike the reads, an unmirrored caller cannot be answered with an empty result: there is no local
        // user to record the preference against. Reporting success and storing nothing would be a lie the user
        // only discovers when the notifications keep arriving.
        if (_currentUser.LocalUserId is not { } userId)
        {
            return Result.NotFound();
        }

        var existing = await _preferenceRepository.GetByUserAndChannelAsync(userId, request.Channel, cancellationToken);

        if (existing is null)
        {
            var preference = NotificationPreference.Create(userId, request.Channel, request.IsEnabled, _timeProvider.GetUtcNow());
            await _preferenceRepository.AddAsync(preference, cancellationToken);
        }
        else
        {
            existing.Update(request.IsEnabled, _timeProvider.GetUtcNow());
            await _preferenceRepository.UpdateAsync(existing, cancellationToken);
        }

        return Result.Success();
    }
}
