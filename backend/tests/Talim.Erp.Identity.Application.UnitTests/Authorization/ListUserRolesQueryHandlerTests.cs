using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Application.Features.Authorization.Queries.ListUserRoles;
using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Ardalis.Result;

namespace Talim.Erp.Identity.Application.UnitTests.Authorization;

public sealed class ListUserRolesQueryHandlerTests
{
    [Fact]
    public async Task Returns_only_roles_the_user_holds()
    {
        var userId = Guid.NewGuid();
        var held = Role.Create("partner-manager", null);
        var other = Role.Create("campaign-manager", null);

        var urRepo = new Mock<IUserRoleRepository>();
        urRepo.Setup(r => r.ListByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([UserRole.Create(userId, held.Id)]);

        var roleRepo = new Mock<IRoleRepository>();
        roleRepo.Setup(r => r.ListAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([held, other]);

        var handler = new ListUserRolesQueryHandler(urRepo.Object, roleRepo.Object);

        var result = await handler.Handle(new ListUserRolesQuery(userId), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        var single = Assert.Single(result.Value);
        Assert.Equal("partner-manager", single.Key);
    }

    [Fact]
    public async Task Returns_empty_when_user_has_no_roles()
    {
        var userId = Guid.NewGuid();

        var urRepo = new Mock<IUserRoleRepository>();
        urRepo.Setup(r => r.ListByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var roleRepo = new Mock<IRoleRepository>();

        var handler = new ListUserRolesQueryHandler(urRepo.Object, roleRepo.Object);

        var result = await handler.Handle(new ListUserRolesQuery(userId), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Empty(result.Value);
        roleRepo.Verify(r => r.ListAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}
