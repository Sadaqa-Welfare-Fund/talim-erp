using Ardalis.Specification;
using Talim.Erp.Notifications.Domain.Aggregates;
using Talim.Erp.Notifications.Domain.Enums;
using Talim.Erp.Notifications.Domain.Specifications;

namespace Talim.Erp.Notifications.Domain.UnitTests.Preferences;

/// <summary>
/// The whole-set read behind the preferences screen. It replaced a lookup per channel, so what matters here is
/// that one predicate still selects exactly the rows those lookups did: every channel of the caller's, and
/// nobody else's.
/// </summary>
public class NotificationPreferencesByUserSpecificationTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Me = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SomebodyElse = new("22222222-2222-2222-2222-222222222222");

    private static NotificationPreference Preference(
        Guid userId, NotificationChannel channel, bool isEnabled = true) =>
        NotificationPreference.Create(userId, channel, isEnabled, Now);

    private static List<NotificationPreference> Evaluate(
        IEnumerable<NotificationPreference> rows, Specification<NotificationPreference> specification) =>
        [.. specification.Evaluate(rows)];

    [Fact]
    public void Selects_every_channel_the_caller_has_stored()
    {
        var email = Preference(Me, NotificationChannel.Email, isEnabled: false);
        var sms = Preference(Me, NotificationChannel.Sms);
        var inApp = Preference(Me, NotificationChannel.InApp);

        var selected = Evaluate([email, sms, inApp], new NotificationPreferencesByUserSpecification(Me));

        Assert.Equal(
            new[] { email.Id, sms.Id, inApp.Id }.OrderBy(id => id),
            selected.Select(preference => preference.Id).OrderBy(id => id));
    }

    /// <summary>The predicate is the only thing standing between one user's screen and another's settings.</summary>
    [Fact]
    public void Another_users_preference_is_not_selected()
    {
        var mine = Preference(Me, NotificationChannel.Email);
        var theirs = Preference(SomebodyElse, NotificationChannel.Email);

        var selected = Evaluate([mine, theirs], new NotificationPreferencesByUserSpecification(Me));

        Assert.Equal(mine.Id, Assert.Single(selected).Id);
    }

    /// <summary>A disabled row is a stored answer, not an absent one — filtering it out here would make the
    /// screen report the default and quietly contradict what the dispatcher does.</summary>
    [Fact]
    public void A_disabled_preference_is_selected()
    {
        var disabled = Preference(Me, NotificationChannel.Sms, isEnabled: false);

        var selected = Evaluate([disabled], new NotificationPreferencesByUserSpecification(Me));

        Assert.False(Assert.Single(selected).IsEnabled);
    }

    [Fact]
    public void A_caller_with_nothing_stored_selects_nothing()
    {
        var theirs = Preference(SomebodyElse, NotificationChannel.InApp);

        var selected = Evaluate([theirs], new NotificationPreferencesByUserSpecification(Me));

        Assert.Empty(selected);
    }
}
