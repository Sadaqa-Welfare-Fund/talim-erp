using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Application.Features.Authorization.Commands.UpdateRole;
using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Ardalis.Result;

namespace Talim.Erp.Identity.Application.UnitTests.Authorization;

public sealed class UpdateRoleCommandHandlerTests
{
    [Fact]
    public async Task Updates_description()
    {
        var role = Role.Create("partner-manager", "old");
        var roleRepo = new Mock<IRoleRepository>();
        roleRepo.Setup(r => r.GetByKeyAsync("partner-manager", It.IsAny<CancellationToken>())).ReturnsAsync(role);

        var handler = new UpdateRoleCommandHandler(roleRepo.Object);
        var result = await handler.Handle(new UpdateRoleCommand("partner-manager", "new"), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal("new", role.Description);
    }

    [Fact]
    public async Task Returns_NotFound_when_role_missing()
    {
        var roleRepo = new Mock<IRoleRepository>();
        roleRepo.Setup(r => r.GetByKeyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((Role?)null);

        var handler = new UpdateRoleCommandHandler(roleRepo.Object);
        var result = await handler.Handle(new UpdateRoleCommand("ghost", "x"), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }
}
