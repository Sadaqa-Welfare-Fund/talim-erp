using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Application.Features.Users.Queries.GetUser;
using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.Identity.Domain.ValueObjects;
using Ardalis.Result;

namespace Talim.Erp.Identity.Application.UnitTests.Features.Users;

public sealed class GetUserQueryHandlerTests
{
    [Fact]
    public async Task Includes_assigned_roles()
    {
        var user = User.Create(ExternalUserId.From("kc-1"), "jdoe", null, null, null, DateTimeOffset.UtcNow);

        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(r => r.GetByExternalIdIncludingDeletedAsync("kc-1", It.IsAny<CancellationToken>())).ReturnsAsync(user);

        var userRoles = new Mock<IUserRoleRepository>();
        userRoles.Setup(r => r.ListRoleKeysByUserIdAsync(user.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(["platform-admin"]);

        var handler = new GetUserQueryHandler(userRepo.Object, userRoles.Object);
        var result = await handler.Handle(new GetUserQuery("kc-1"), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal(["platform-admin"], result.Value.Roles);
    }

    [Fact]
    public async Task NotFound_when_missing()
    {
        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(r => r.GetByExternalIdIncludingDeletedAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((User?)null);
        var userRoles = new Mock<IUserRoleRepository>();

        var handler = new GetUserQueryHandler(userRepo.Object, userRoles.Object);
        var result = await handler.Handle(new GetUserQuery("ghost"), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
        userRoles.Verify(r => r.ListRoleKeysByUserIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static User DeletedUser()
    {
        var user = User.Create(ExternalUserId.From("kc-gone"), "gone", null, null, null, DateTimeOffset.UtcNow);
        user.Delete(null, DateTimeOffset.UtcNow);
        return user;
    }

    [Fact]
    public async Task Deleted_user_is_NotFound_by_default()
    {
        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(r => r.GetByExternalIdIncludingDeletedAsync("kc-gone", It.IsAny<CancellationToken>())).ReturnsAsync(DeletedUser());

        var handler = new GetUserQueryHandler(userRepo.Object, new Mock<IUserRoleRepository>().Object);
        var result = await handler.Handle(new GetUserQuery("kc-gone"), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task Deleted_user_is_returned_inactive_when_IncludeDeleted()
    {
        var deleted = DeletedUser();
        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(r => r.GetByExternalIdIncludingDeletedAsync("kc-gone", It.IsAny<CancellationToken>())).ReturnsAsync(deleted);
        var userRoles = new Mock<IUserRoleRepository>();
        userRoles.Setup(r => r.ListRoleKeysByUserIdAsync(deleted.Id, It.IsAny<CancellationToken>())).ReturnsAsync([]);

        var handler = new GetUserQueryHandler(userRepo.Object, userRoles.Object);
        var result = await handler.Handle(new GetUserQuery("kc-gone", IncludeDeleted: true), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal(deleted.Id, result.Value.Id);
        Assert.False(result.Value.IsActive);
    }
}
