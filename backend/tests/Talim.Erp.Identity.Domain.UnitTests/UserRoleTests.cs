using System;
using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Xunit;

namespace Talim.Erp.Identity.Domain.UnitTests;

public sealed class UserRoleTests
{
    [Fact]
    public void Create_sets_both_ids_and_generates_id()
    {
        var userId = Guid.NewGuid();
        var roleId = Guid.NewGuid();

        var userRole = UserRole.Create(userId, roleId);

        Assert.NotEqual(Guid.Empty, userRole.Id);
        Assert.Equal(userId, userRole.UserId);
        Assert.Equal(roleId, userRole.RoleId);
    }

    [Fact]
    public void Create_rejects_empty_userId()
        => Assert.Throws<ArgumentException>(() => UserRole.Create(Guid.Empty, Guid.NewGuid()));

    [Fact]
    public void Create_rejects_empty_roleId()
        => Assert.Throws<ArgumentException>(() => UserRole.Create(Guid.NewGuid(), Guid.Empty));
}
