using System;
using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Xunit;

namespace Talim.Erp.Identity.Domain.UnitTests;

public sealed class UserRoleAuditEntryTests
{
    [Fact]
    public void Record_sets_fields()
    {
        var userId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var actor = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        var entry = UserRoleAuditEntry.Record(userId, roleId, "partner-manager", UserRoleAuditEntry.Assigned, actor, now);

        Assert.NotEqual(Guid.Empty, entry.Id);
        Assert.Equal(userId, entry.UserId);
        Assert.Equal(roleId, entry.RoleId);
        Assert.Equal("partner-manager", entry.RoleKey);
        Assert.Equal(UserRoleAuditEntry.Assigned, entry.Action);
        Assert.Equal(actor, entry.ActorUserId);
        Assert.Equal(now, entry.OccurredUtc);
    }

    [Fact]
    public void Record_allows_null_actor()
    {
        var entry = UserRoleAuditEntry.Record(Guid.NewGuid(), Guid.NewGuid(), "r", UserRoleAuditEntry.Revoked, null, DateTimeOffset.UtcNow);
        Assert.Null(entry.ActorUserId);
    }

    [Fact]
    public void Record_rejects_empty_userId() =>
        Assert.Throws<ArgumentException>(() =>
            UserRoleAuditEntry.Record(Guid.Empty, Guid.NewGuid(), "r", UserRoleAuditEntry.Assigned, null, DateTimeOffset.UtcNow));

    [Fact]
    public void Record_rejects_blank_action() =>
        Assert.Throws<ArgumentException>(() =>
            UserRoleAuditEntry.Record(Guid.NewGuid(), Guid.NewGuid(), "r", "  ", null, DateTimeOffset.UtcNow));
}
