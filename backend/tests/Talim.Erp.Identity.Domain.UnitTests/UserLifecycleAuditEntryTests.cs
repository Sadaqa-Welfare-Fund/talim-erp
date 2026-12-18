using System;
using Talim.Erp.Identity.Domain.Aggregates.User;
using Xunit;

namespace Talim.Erp.Identity.Domain.UnitTests;

public sealed class UserLifecycleAuditEntryTests
{
    [Fact]
    public void Record_sets_fields()
    {
        var userId = Guid.NewGuid();
        var actor = Guid.NewGuid();
        var now = new DateTimeOffset(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);

        var entry = UserLifecycleAuditEntry.Record(userId, UserLifecycleAuditEntry.Deactivated, actor, now);

        Assert.NotEqual(Guid.Empty, entry.Id);
        Assert.Equal(userId, entry.UserId);
        Assert.Equal("Deactivated", entry.Action);
        Assert.Equal(actor, entry.ActorUserId);
        Assert.Equal(now, entry.OccurredUtc);
    }

    [Fact]
    public void Actions_are_stable_strings()
    {
        Assert.Equal("Deactivated", UserLifecycleAuditEntry.Deactivated);
        Assert.Equal("Reactivated", UserLifecycleAuditEntry.Reactivated);
        Assert.Equal("Deleted", UserLifecycleAuditEntry.Deleted);
    }

    [Fact]
    public void Record_allows_null_actor()
    {
        var entry = UserLifecycleAuditEntry.Record(Guid.NewGuid(), UserLifecycleAuditEntry.Deleted, null, DateTimeOffset.UtcNow);
        Assert.Null(entry.ActorUserId);
    }

    [Fact]
    public void Record_rejects_empty_userId() =>
        Assert.Throws<ArgumentException>(() =>
            UserLifecycleAuditEntry.Record(Guid.Empty, UserLifecycleAuditEntry.Deactivated, null, DateTimeOffset.UtcNow));

    [Fact]
    public void Record_rejects_blank_action() =>
        Assert.Throws<ArgumentException>(() =>
            UserLifecycleAuditEntry.Record(Guid.NewGuid(), " ", null, DateTimeOffset.UtcNow));
}
