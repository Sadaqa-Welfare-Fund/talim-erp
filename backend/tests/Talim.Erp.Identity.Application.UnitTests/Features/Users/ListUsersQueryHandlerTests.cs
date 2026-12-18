using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Application.Features.Users.Queries.ListUsers;
using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.Identity.Domain.ValueObjects;
using Ardalis.Result;

namespace Talim.Erp.Identity.Application.UnitTests.Features.Users;

public sealed class ListUsersQueryHandlerTests
{
    private static Mock<IUserRoleRepository> EmptyRoles()
    {
        var m = new Mock<IUserRoleRepository>();
        m.Setup(r => r.ListRoleKeysByUserIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, IReadOnlyList<string>>());
        return m;
    }

    [Fact]
    public async Task Handle_surfaces_total_count_and_page_metadata()
    {
        var repository = new Mock<IUserRepository>();
        repository
            .Setup(r => r.ListPagedAsync(2, 20, null, null, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(((IReadOnlyList<User>)Array.Empty<User>(), 137));

        var handler = new ListUsersQueryHandler(repository.Object, EmptyRoles().Object, new Mock<IRoleRepository>().Object);

        var result = await handler.Handle(new ListUsersQuery(2, 20), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal(137, result.Value.TotalCount);
        Assert.Equal(7, result.Value.TotalPages);
        Assert.Empty(result.Value.Items);
    }

    [Fact]
    public async Task Handle_attaches_roles_per_user_without_leaking()
    {
        var u1 = User.Create(ExternalUserId.From(Guid.NewGuid().ToString()), "u1", null, null, null, DateTimeOffset.UtcNow);
        var u2 = User.Create(ExternalUserId.From(Guid.NewGuid().ToString()), "u2", null, null, null, DateTimeOffset.UtcNow);

        var repository = new Mock<IUserRepository>();
        repository.Setup(r => r.ListPagedAsync(1, 20, null, null, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(((IReadOnlyList<User>)[u1, u2], 2));

        var userRoles = new Mock<IUserRoleRepository>();
        userRoles.Setup(r => r.ListRoleKeysByUserIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, IReadOnlyList<string>> { [u1.Id] = ["partner-manager"] });

        var handler = new ListUsersQueryHandler(repository.Object, userRoles.Object, new Mock<IRoleRepository>().Object);
        var result = await handler.Handle(new ListUsersQuery(1, 20), CancellationToken.None);

        var items = result.Value.Items.ToList();
        Assert.Equal(["partner-manager"], items.Single(i => i.Id == u1.Id).Roles);
        Assert.Empty(items.Single(i => i.Id == u2.Id).Roles);
    }

    [Fact]
    public async Task Role_filter_resolves_key_and_passes_roleId()
    {
        var role = Role.Create("partner-manager", null);
        var roleRepo = new Mock<IRoleRepository>();
        roleRepo.Setup(r => r.GetByKeyAsync("partner-manager", It.IsAny<CancellationToken>())).ReturnsAsync(role);

        var repository = new Mock<IUserRepository>();
        repository.Setup(r => r.ListPagedAsync(1, 20, "felipe", role.Id, true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(((IReadOnlyList<User>)Array.Empty<User>(), 0));

        var handler = new ListUsersQueryHandler(repository.Object, EmptyRoles().Object, roleRepo.Object);

        var result = await handler.Handle(
            new ListUsersQuery(1, 20, Search: "felipe", RoleKey: "partner-manager", IncludeInactive: true),
            CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        repository.Verify(r => r.ListPagedAsync(1, 20, "felipe", role.Id, true, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Unknown_role_key_returns_empty_page_without_querying()
    {
        var roleRepo = new Mock<IRoleRepository>();
        roleRepo.Setup(r => r.GetByKeyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((Role?)null);

        var repository = new Mock<IUserRepository>();

        var handler = new ListUsersQueryHandler(repository.Object, EmptyRoles().Object, roleRepo.Object);

        var result = await handler.Handle(new ListUsersQuery(1, 20, RoleKey: "ghost"), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Empty(result.Value.Items);
        Assert.Equal(0, result.Value.TotalCount);
        repository.Verify(r => r.ListPagedAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<Guid?>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
