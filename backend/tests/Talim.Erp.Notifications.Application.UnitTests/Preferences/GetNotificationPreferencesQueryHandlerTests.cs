using Ardalis.Result;
using Talim.Erp.Notifications.Application.Contracts.Persistence;
using Talim.Erp.Notifications.Application.DTOs;
using Talim.Erp.Notifications.Application.Features.Preferences.Queries.GetNotificationPreferences;
using Talim.Erp.Notifications.Domain.Aggregates;
using Talim.Erp.Notifications.Domain.Enums;
using Talim.Erp.SharedKernel.Identity;

namespace Talim.Erp.Notifications.Application.UnitTests.Preferences;

/// <summary>
/// The preferences read. Two things are worth pinning: that an absent row is reported as enabled — the rule
/// <c>NotificationDispatcher</c> actually applies, so a screen saying anything else would be describing the
/// database rather than the behaviour — and that the whole set costs one query, which is the reason the
/// per-channel loop that used to stand in the handler is gone.
/// </summary>
public class GetNotificationPreferencesQueryHandlerTests
{
    private static readonly Guid Caller = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 8, 10, 12, 0, 0, TimeSpan.Zero);

    private readonly Mock<INotificationPreferenceRepository> _repository = new();
    private readonly Mock<ICurrentUserContext> _currentUser = new();

    public GetNotificationPreferencesQueryHandlerTests()
    {
        _currentUser.SetupGet(context => context.LocalUserId).Returns(Caller);

        _repository
            .Setup(repository => repository.ListByUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
    }

    private GetNotificationPreferencesQueryHandler Handler() => new(_repository.Object, _currentUser.Object);

    private void Stored(params NotificationPreference[] preferences) =>
        _repository
            .Setup(repository => repository.ListByUserAsync(Caller, It.IsAny<CancellationToken>()))
            .ReturnsAsync(preferences);

    private static NotificationPreference Preference(NotificationChannel channel, bool isEnabled) =>
        NotificationPreference.Create(Caller, channel, isEnabled, Now);

    private static bool IsEnabledFor(
        IReadOnlyCollection<NotificationPreferenceDto> preferences, NotificationChannel channel) =>
        preferences.Single(preference => preference.Channel == channel.Name).IsEnabled;

    [Fact]
    public async Task Every_channel_is_reported()
    {
        var result = await Handler().Handle(new GetNotificationPreferencesQuery(), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal(
            NotificationChannel.List.Select(channel => channel.Name).OrderBy(name => name),
            result.Value.Select(preference => preference.Channel).OrderBy(name => name));
    }

    /// <summary>An absent row means enabled because that is what the dispatcher does with one.</summary>
    [Fact]
    public async Task A_channel_the_caller_never_set_is_reported_enabled()
    {
        var result = await Handler().Handle(new GetNotificationPreferencesQuery(), CancellationToken.None);

        Assert.All(result.Value, preference => Assert.True(preference.IsEnabled));
    }

    [Fact]
    public async Task A_stored_preference_overrides_the_default()
    {
        Stored(Preference(NotificationChannel.Email, isEnabled: false));

        var result = await Handler().Handle(new GetNotificationPreferencesQuery(), CancellationToken.None);

        Assert.False(IsEnabledFor(result.Value, NotificationChannel.Email));
        Assert.True(IsEnabledFor(result.Value, NotificationChannel.Sms));
        Assert.True(IsEnabledFor(result.Value, NotificationChannel.InApp));
    }

    /// <summary>A stored <c>true</c> and an absent row report the same thing, and both must survive the map.</summary>
    [Fact]
    public async Task A_partially_stored_set_reports_stored_and_default_side_by_side()
    {
        Stored(
            Preference(NotificationChannel.Email, isEnabled: true),
            Preference(NotificationChannel.Sms, isEnabled: false));

        var result = await Handler().Handle(new GetNotificationPreferencesQuery(), CancellationToken.None);

        Assert.True(IsEnabledFor(result.Value, NotificationChannel.Email));
        Assert.False(IsEnabledFor(result.Value, NotificationChannel.Sms));
        Assert.True(IsEnabledFor(result.Value, NotificationChannel.InApp));
    }

    /// <summary>The point of the whole-set read: one round trip regardless of how many channels exist. A loop
    /// that queried per channel passed every other test in this file.</summary>
    [Fact]
    public async Task The_whole_set_costs_one_query()
    {
        await Handler().Handle(new GetNotificationPreferencesQuery(), CancellationToken.None);

        _repository.Verify(
            repository => repository.ListByUserAsync(Caller, It.IsAny<CancellationToken>()), Times.Once);
        _repository.Verify(
            repository => repository.GetByUserAndChannelAsync(
                It.IsAny<Guid>(), It.IsAny<NotificationChannel>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    /// <summary>An authenticated caller the local mirror has not seen yet. No stored rows can contradict the
    /// defaults, so the defaults are the answer — and there is nothing to query for.</summary>
    [Fact]
    public async Task An_unmirrored_caller_reads_the_defaults_without_querying()
    {
        _currentUser.SetupGet(context => context.LocalUserId).Returns((Guid?)null);

        var result = await Handler().Handle(new GetNotificationPreferencesQuery(), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal(NotificationChannel.List.Count, result.Value.Count);
        Assert.All(result.Value, preference => Assert.True(preference.IsEnabled));
        _repository.Verify(
            repository => repository.ListByUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }
}
