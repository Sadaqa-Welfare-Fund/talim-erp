using System.Net;
using Talim.Erp.Identity.Application.Contracts.External;
using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Application.Contracts.Services;
using Talim.Erp.Identity.Application.Features.Users.Commands.DeactivateUser;
using Talim.Erp.Identity.Application.Features.Users.Commands.DeleteUser;
using Talim.Erp.Identity.Application.Features.Users.Commands.ReactivateUser;
using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.Identity.Domain.ValueObjects;
using Talim.Erp.SharedKernel.Exceptions;
using Talim.Erp.SharedKernel.Identity;
using Ardalis.Result;
using Microsoft.Extensions.Logging.Abstractions;
using AuthzPermissions = Talim.Erp.Identity.Abstractions.Authorization.Permissions;

namespace Talim.Erp.Identity.Application.UnitTests.Features.Users;

public sealed class UserLifecycleCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid ActorId = Guid.NewGuid();

    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    /// <summary>All collaborators of the lifecycle handlers, loose mocks with "happy" defaults.</summary>
    private sealed class Harness
    {
        public Mock<IUserRepository> Users { get; } = new();
        public Mock<IUserRoleRepository> UserRoles { get; } = new();
        public Mock<ISeedAdminPolicy> Seed { get; } = new();
        public Mock<IExternalDirectoryClient> Directory { get; } = new();
        public Mock<IUserRoleRevoker> Revoker { get; } = new();
        public Mock<IUserLifecycleAuditRepository> Audit { get; } = new();
        public Mock<ICurrentUserContext> CurrentUser { get; } = new();
        public List<string> Calls { get; } = [];

        public Harness(User? user)
        {
            CurrentUser.Setup(c => c.LocalUserId).Returns(ActorId);
            if (user is not null)
            {
                Users.Setup(r => r.GetByIdIncludingDeletedAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(user);
            }

            Revoker.Setup(r => r.RevokeAllAsync(It.IsAny<Guid>(), It.IsAny<Guid?>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
                .Callback(() => Calls.Add($"revoke(active={user?.IsActive})"))
                .Returns(Task.CompletedTask);
        }

        public DeactivateUserCommandHandler Deactivate() => new(
            Users.Object, UserRoles.Object, Seed.Object, Directory.Object, Revoker.Object, Audit.Object,
            CurrentUser.Object, new FakeTimeProvider(Now), NullLogger<DeactivateUserCommandHandler>.Instance);

        public ReactivateUserCommandHandler Reactivate() => new(
            Users.Object, Directory.Object, Revoker.Object, Audit.Object,
            CurrentUser.Object, new FakeTimeProvider(Now), NullLogger<ReactivateUserCommandHandler>.Instance);

        public DeleteUserCommandHandler Delete() => new(
            Users.Object, UserRoles.Object, Seed.Object, Directory.Object, Revoker.Object, Audit.Object,
            CurrentUser.Object, new FakeTimeProvider(Now), NullLogger<DeleteUserCommandHandler>.Instance);

        public void VerifyNoDirectoryCall() => Directory.VerifyNoOtherCalls();

        public void VerifyNoWrite()
        {
            Revoker.VerifyNoOtherCalls();
            Audit.VerifyNoOtherCalls();
        }
    }

    private static User DeletedUser()
    {
        var user = NewUser();
        user.Delete(null, Now.AddDays(-1));
        return user;
    }

    private static User NewUser(bool active = true)
    {
        var user = User.Create(ExternalUserId.From("kc-" + Guid.NewGuid()), "jdoe", "jdoe@talim.org", null, null, Now);
        if (!active)
        {
            user.Deactivate();
        }

        return user;
    }

    // ---------------- messages ----------------

    [Fact]
    public void Messages_match_the_contract()
    {
        Assert.Equal("User not found.", UserLifecycleMessages.NotFound);
        Assert.Equal("You can't deactivate or delete yourself.", UserLifecycleMessages.Self);
        Assert.Equal("Remove this user from the seed admin configuration first.", UserLifecycleMessages.SeedAdmin);
        Assert.Equal("This is the last active member who can manage access.", UserLifecycleMessages.LastAccessManager);
        Assert.Equal("This member was deleted.", UserLifecycleMessages.Deleted);
        Assert.Equal("This member was deleted and can't be reactivated.", UserLifecycleMessages.DeletedCannotReactivate);
        Assert.Equal(
            "The identity provider refused the change: its service account is missing the manage-users permission. " +
            "Ask an administrator to fix the Keycloak service-account roles.",
            UserLifecycleMessages.DirectoryForbidden);
        Assert.Equal("The identity provider couldn't complete the change. Try again later.", UserLifecycleMessages.DirectoryFailed);
        Assert.Equal("Reactivate the member before assigning roles.", UserLifecycleMessages.ReactivateBeforeAssign);
    }

    // ---------------- deactivate ----------------

    [Fact]
    public async Task Deactivate_unknown_user_is_NotFound()
    {
        var h = new Harness(null);

        var result = await h.Deactivate().Handle(new DeactivateUserCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
        Assert.Equal([UserLifecycleMessages.NotFound], result.Errors);
        h.VerifyNoDirectoryCall();
    }

    [Fact]
    public async Task Deactivate_self_is_Conflict_without_directory_call()
    {
        var user = NewUser();
        var h = new Harness(user);
        h.CurrentUser.Setup(c => c.LocalUserId).Returns(user.Id);

        var result = await h.Deactivate().Handle(new DeactivateUserCommand(user.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Conflict, result.Status);
        Assert.Equal([UserLifecycleMessages.Self], result.Errors);
        h.VerifyNoDirectoryCall();
        h.VerifyNoWrite();
    }

    [Fact]
    public async Task Deactivate_seed_admin_is_Conflict_without_directory_call()
    {
        var user = NewUser();
        var h = new Harness(user);
        h.Seed.Setup(s => s.IsSeedAdmin(user)).Returns(true);

        var result = await h.Deactivate().Handle(new DeactivateUserCommand(user.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Conflict, result.Status);
        Assert.Equal([UserLifecycleMessages.SeedAdmin], result.Errors);
        h.VerifyNoDirectoryCall();
        h.VerifyNoWrite();
    }

    [Fact]
    public async Task Deactivate_last_access_manager_is_Conflict_without_directory_call()
    {
        var user = NewUser();
        var h = new Harness(user);
        h.UserRoles.Setup(r => r.IsLastActiveHolderAsync(user.Id, AuthzPermissions.AuthzManage, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await h.Deactivate().Handle(new DeactivateUserCommand(user.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Conflict, result.Status);
        Assert.Equal([UserLifecycleMessages.LastAccessManager], result.Errors);
        h.VerifyNoDirectoryCall();
        h.VerifyNoWrite();
    }

    [Fact]
    public async Task Deactivate_disables_logs_out_revokes_and_audits()
    {
        var user = NewUser();
        var h = new Harness(user);

        var result = await h.Deactivate().Handle(new DeactivateUserCommand(user.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.False(user.IsActive);
        h.Directory.Verify(d => d.SetUserEnabledAsync(user.ExternalId.Value, false, It.IsAny<CancellationToken>()), Times.Once);
        h.Directory.Verify(d => d.LogoutUserAsync(user.ExternalId.Value, It.IsAny<CancellationToken>()), Times.Once);
        h.Revoker.Verify(r => r.RevokeAllAsync(user.Id, ActorId, Now, It.IsAny<CancellationToken>()), Times.Once);
        h.Audit.Verify(a => a.Add(It.Is<UserLifecycleAuditEntry>(e =>
            e.UserId == user.Id && e.Action == UserLifecycleAuditEntry.Deactivated && e.ActorUserId == ActorId && e.OccurredUtc == Now)),
            Times.Once);
    }

    [Fact]
    public async Task Deactivate_already_inactive_user_still_clears_leftover_roles()
    {
        var user = NewUser(active: false);
        var h = new Harness(user);

        var result = await h.Deactivate().Handle(new DeactivateUserCommand(user.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        h.Revoker.Verify(r => r.RevokeAllAsync(user.Id, ActorId, Now, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, UserLifecycleMessages.DirectoryForbidden)]
    [InlineData(HttpStatusCode.InternalServerError, UserLifecycleMessages.DirectoryFailed)]
    public async Task Deactivate_directory_refusal_is_Unavailable_and_writes_nothing(HttpStatusCode status, string message)
    {
        var user = NewUser();
        var h = new Harness(user);
        h.Directory.Setup(d => d.SetUserEnabledAsync(It.IsAny<string>(), false, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KeycloakAdminException(status, "body"));

        var result = await h.Deactivate().Handle(new DeactivateUserCommand(user.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Unavailable, result.Status);
        Assert.Equal([message], result.Errors);
        Assert.True(user.IsActive);
        h.VerifyNoWrite();
    }

    // ---------------- reactivate ----------------

    [Fact]
    public async Task Reactivate_unknown_user_is_NotFound()
    {
        var h = new Harness(null);

        var result = await h.Reactivate().Handle(new ReactivateUserCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
        h.VerifyNoDirectoryCall();
    }

    [Fact]
    public async Task Reactivate_self_is_Conflict()
    {
        var user = NewUser(active: false);
        var h = new Harness(user);
        h.CurrentUser.Setup(c => c.LocalUserId).Returns(user.Id);

        var result = await h.Reactivate().Handle(new ReactivateUserCommand(user.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Conflict, result.Status);
        Assert.Equal([UserLifecycleMessages.Self], result.Errors);
        h.VerifyNoDirectoryCall();
    }

    [Fact]
    public async Task Reactivate_active_user_is_a_no_op()
    {
        var user = NewUser();
        var h = new Harness(user);

        var result = await h.Reactivate().Handle(new ReactivateUserCommand(user.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        h.VerifyNoDirectoryCall();
        h.VerifyNoWrite();
    }

    [Fact]
    public async Task Reactivate_enables_revokes_leftovers_before_activating_and_audits()
    {
        var user = NewUser(active: false);
        var h = new Harness(user);

        var result = await h.Reactivate().Handle(new ReactivateUserCommand(user.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.True(user.IsActive);
        Assert.Equal(["revoke(active=False)"], h.Calls);
        h.Directory.Verify(d => d.SetUserEnabledAsync(user.ExternalId.Value, true, It.IsAny<CancellationToken>()), Times.Once);
        h.Audit.Verify(a => a.Add(It.Is<UserLifecycleAuditEntry>(e =>
            e.UserId == user.Id && e.Action == UserLifecycleAuditEntry.Reactivated && e.ActorUserId == ActorId)), Times.Once);
    }

    [Fact]
    public async Task Reactivate_missing_directory_account_is_Unavailable_DirectoryFailed()
    {
        var user = NewUser(active: false);
        var h = new Harness(user);
        h.Directory.Setup(d => d.SetUserEnabledAsync(It.IsAny<string>(), true, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KeycloakAdminException(HttpStatusCode.NotFound, "{}"));

        var result = await h.Reactivate().Handle(new ReactivateUserCommand(user.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Unavailable, result.Status);
        Assert.Equal([UserLifecycleMessages.DirectoryFailed], result.Errors);
        Assert.False(user.IsActive);
        h.VerifyNoWrite();
    }

    [Fact]
    public async Task Reactivate_forbidden_is_Unavailable_DirectoryForbidden()
    {
        var user = NewUser(active: false);
        var h = new Harness(user);
        h.Directory.Setup(d => d.SetUserEnabledAsync(It.IsAny<string>(), true, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KeycloakAdminException(HttpStatusCode.Forbidden, "{}"));

        var result = await h.Reactivate().Handle(new ReactivateUserCommand(user.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Unavailable, result.Status);
        Assert.Equal([UserLifecycleMessages.DirectoryForbidden], result.Errors);
    }

    // ---------------- deleted members ----------------

    [Fact]
    public async Task Deactivate_deleted_user_is_Conflict_Deleted()
    {
        var user = DeletedUser();
        var h = new Harness(user);

        var result = await h.Deactivate().Handle(new DeactivateUserCommand(user.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Conflict, result.Status);
        Assert.Equal([UserLifecycleMessages.Deleted], result.Errors);
        h.VerifyNoDirectoryCall();
        h.VerifyNoWrite();
    }

    [Fact]
    public async Task Reactivate_deleted_user_is_Conflict_DeletedCannotReactivate()
    {
        var user = DeletedUser();
        var h = new Harness(user);

        var result = await h.Reactivate().Handle(new ReactivateUserCommand(user.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Conflict, result.Status);
        Assert.Equal([UserLifecycleMessages.DeletedCannotReactivate], result.Errors);
        h.VerifyNoDirectoryCall();
        h.VerifyNoWrite();
    }

    // ---------------- delete ----------------

    [Fact]
    public async Task Delete_unknown_user_is_NotFound()
    {
        var h = new Harness(null);

        var result = await h.Delete().Handle(new DeleteUserCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
        Assert.Equal([UserLifecycleMessages.NotFound], result.Errors);
    }

    [Fact]
    public async Task Delete_already_deleted_user_is_a_no_op_success()
    {
        var user = DeletedUser();
        var h = new Harness(user);

        var result = await h.Delete().Handle(new DeleteUserCommand(user.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        h.VerifyNoDirectoryCall();
        h.VerifyNoWrite();
    }

    [Fact]
    public async Task Delete_self_is_Conflict()
    {
        var user = NewUser();
        var h = new Harness(user);
        h.CurrentUser.Setup(c => c.LocalUserId).Returns(user.Id);

        var result = await h.Delete().Handle(new DeleteUserCommand(user.Id), CancellationToken.None);

        Assert.Equal([UserLifecycleMessages.Self], result.Errors);
        h.VerifyNoDirectoryCall();
    }

    [Fact]
    public async Task Delete_seed_admin_is_Conflict()
    {
        var user = NewUser();
        var h = new Harness(user);
        h.Seed.Setup(s => s.IsSeedAdmin(user)).Returns(true);

        var result = await h.Delete().Handle(new DeleteUserCommand(user.Id), CancellationToken.None);

        Assert.Equal([UserLifecycleMessages.SeedAdmin], result.Errors);
        h.VerifyNoDirectoryCall();
    }

    [Fact]
    public async Task Delete_last_access_manager_is_Conflict()
    {
        var user = NewUser();
        var h = new Harness(user);
        h.UserRoles.Setup(r => r.IsLastActiveHolderAsync(user.Id, AuthzPermissions.AuthzManage, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await h.Delete().Handle(new DeleteUserCommand(user.Id), CancellationToken.None);

        Assert.Equal([UserLifecycleMessages.LastAccessManager], result.Errors);
        h.VerifyNoDirectoryCall();
    }

    [Fact]
    public async Task Delete_removes_keycloak_account_soft_deletes_revokes_and_audits()
    {
        var user = NewUser();
        var h = new Harness(user);

        var result = await h.Delete().Handle(new DeleteUserCommand(user.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.True(user.IsDeleted);
        Assert.Equal(ActorId.ToString(), user.DeletedBy);
        Assert.Equal(Now, user.DeletedOnUtc);
        Assert.False(user.IsActive);
        h.Directory.Verify(d => d.DeleteUserAsync(user.ExternalId.Value, It.IsAny<CancellationToken>()), Times.Once);
        h.Revoker.Verify(r => r.RevokeAllAsync(user.Id, ActorId, Now, It.IsAny<CancellationToken>()), Times.Once);
        h.Audit.Verify(a => a.Add(It.Is<UserLifecycleAuditEntry>(e =>
            e.UserId == user.Id && e.Action == UserLifecycleAuditEntry.Deleted && e.ActorUserId == ActorId && e.OccurredUtc == Now)),
            Times.Once);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, UserLifecycleMessages.DirectoryForbidden)]
    [InlineData(HttpStatusCode.BadGateway, UserLifecycleMessages.DirectoryFailed)]
    public async Task Delete_directory_refusal_is_Unavailable_and_writes_nothing(HttpStatusCode status, string message)
    {
        var user = NewUser();
        var h = new Harness(user);
        h.Directory.Setup(d => d.DeleteUserAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KeycloakAdminException(status, "body"));

        var result = await h.Delete().Handle(new DeleteUserCommand(user.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Unavailable, result.Status);
        Assert.Equal([message], result.Errors);
        Assert.False(user.IsDeleted);
        h.VerifyNoWrite();
    }
}
