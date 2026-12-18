using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.Identity.Domain.ValueObjects;

namespace Talim.Erp.Identity.Domain.UnitTests;

public class UserTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_SetsAllProperties()
    {
        var externalId = ExternalUserId.From("kc-123");
        var user = User.Create(externalId, "jdoe", "j@test.com", "John", "Doe", Now);

        Assert.Equal("kc-123", user.ExternalId.Value);
        Assert.Equal("jdoe", user.Username);
        Assert.Equal("j@test.com", user.Email);
        Assert.Equal("John", user.FirstName);
        Assert.Equal("Doe", user.LastName);
        Assert.True(user.IsActive);
        Assert.NotEqual(Guid.Empty, user.Id);
        Assert.Equal(Now, user.LastSyncedUtc);
    }

    [Fact]
    public void CreateFromExternalSync_SetsEmailAsUsername()
    {
        var externalId = ExternalUserId.From("kc-456");
        var user = User.CreateFromExternalSync(externalId, "sync@test.com", "Jane Doe", Now);

        Assert.Equal("sync@test.com", user.Username);
        Assert.Equal("sync@test.com", user.Email);
        Assert.Equal("Jane", user.FirstName);
        Assert.Equal("Doe", user.LastName);
    }

    [Fact]
    public void DisplayName_ReturnsFullName_WhenPresent()
    {
        var user = User.Create(ExternalUserId.From("kc-1"), "jdoe", null, "John", "Doe", Now);
        Assert.Equal("John Doe", user.DisplayName);
    }

    [Fact]
    public void DisplayName_ReturnsUsername_WhenNoName()
    {
        var user = User.Create(ExternalUserId.From("kc-2"), "jdoe", null, null, null, Now);
        Assert.Equal("jdoe", user.DisplayName);
    }

    [Fact]
    public void UpdateFromSync_UpdatesAllFields()
    {
        var user = User.Create(ExternalUserId.From("kc-3"), "old", "old@test.com", "Old", "Name", Now);

        var later = Now.AddHours(1);
        user.UpdateFromSync("newuser", "new@test.com", "New", "Name", false, later);

        Assert.Equal("newuser", user.Username);
        Assert.Equal("new@test.com", user.Email);
        Assert.Equal("New", user.FirstName);
        Assert.False(user.IsActive);
        Assert.Equal(later, user.LastSyncedUtc);
    }

    [Fact]
    public void Deactivate_SetsIsActiveFalse()
    {
        var user = User.Create(ExternalUserId.From("kc-4"), "u", null, null, null, Now);
        Assert.True(user.IsActive);

        user.Deactivate();
        Assert.False(user.IsActive);
    }

    [Fact]
    public void Activate_SetsIsActiveTrue()
    {
        var user = User.Create(ExternalUserId.From("kc-5"), "u", null, null, null, Now);
        user.Deactivate();

        user.Activate();
        Assert.True(user.IsActive);
    }

    [Fact]
    public void Create_Throws_WhenUsernameNull()
    {
        Assert.ThrowsAny<ArgumentException>(() =>
            User.Create(ExternalUserId.From("kc-6"), null!, null, null, null, Now));
    }

    [Fact]
    public void Create_TrimsWhitespace()
    {
        var user = User.Create(ExternalUserId.From("kc-7"), " jdoe ", " j@test.com ", " John ", " Doe ", Now);
        Assert.Equal("jdoe", user.Username);
        Assert.Equal("j@test.com", user.Email);
        Assert.Equal("John", user.FirstName);
        Assert.Equal("Doe", user.LastName);
    }

    private static User NewUser() => User.Create(ExternalUserId.From("kc-del"), "jdoe", "j@test.com", "John", "Doe", Now);

    [Fact]
    public void Delete_marks_deleted_by_actor_and_deactivates()
    {
        var user = NewUser();
        var actor = Guid.NewGuid();

        user.Delete(actor, Now);

        Assert.True(user.IsDeleted);
        Assert.Equal(Now, user.DeletedOnUtc);
        Assert.Equal(actor.ToString(), user.DeletedBy);
        Assert.False(user.IsActive);
    }

    [Fact]
    public void Delete_twice_keeps_the_first_deletion()
    {
        var user = NewUser();
        user.Delete(null, Now);

        user.Delete(Guid.NewGuid(), Now.AddDays(1));

        Assert.Equal(Now, user.DeletedOnUtc);
        Assert.Null(user.DeletedBy);
    }

    [Fact]
    public void Activate_on_deleted_user_throws()
    {
        var user = NewUser();
        user.Delete(null, Now);

        Assert.Throws<InvalidOperationException>(user.Activate);
        Assert.False(user.IsActive);
    }

    [Fact]
    public void Restore_is_forbidden_because_deletion_is_final()
    {
        var user = NewUser();
        user.Delete(null, Now);

        Assert.Throws<InvalidOperationException>(user.Restore);
        Assert.True(user.IsDeleted);
    }

    [Fact]
    public void UpdateFromSync_never_reactivates_a_deleted_user()
    {
        var user = NewUser();
        user.Delete(null, Now);

        user.UpdateFromSync("jdoe", "j@test.com", "John", "Doe", isActive: true, Now);

        Assert.False(user.IsActive);
    }

    [Fact]
    public void UpdateFromSync_still_activates_a_live_user()
    {
        var user = NewUser();
        user.Deactivate();

        user.UpdateFromSync("jdoe", "j@test.com", "John", "Doe", isActive: true, Now);

        Assert.True(user.IsActive);
    }
}
