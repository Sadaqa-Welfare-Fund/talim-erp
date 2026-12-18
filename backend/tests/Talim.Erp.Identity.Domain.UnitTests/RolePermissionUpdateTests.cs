using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Xunit;

namespace Talim.Erp.Identity.Domain.UnitTests;

public sealed class RolePermissionUpdateTests
{
    [Fact]
    public void Role_Update_changes_description_keeps_key()
    {
        var role = Role.Create("partner-manager", "old");
        role.Update("new description");

        Assert.Equal("new description", role.Description);
        Assert.Equal("partner-manager", role.Key);
    }

    [Fact]
    public void Role_Update_allows_null_description()
    {
        var role = Role.Create("partner-manager", "old");
        role.Update(null);
        Assert.Null(role.Description);
    }

    [Fact]
    public void Permission_Update_changes_description_keeps_key()
    {
        var perm = Permission.Create("cms.read", "old", isSystem: false);
        perm.Update("new");

        Assert.Equal("new", perm.Description);
        Assert.Equal("cms.read", perm.Key);
    }
}
