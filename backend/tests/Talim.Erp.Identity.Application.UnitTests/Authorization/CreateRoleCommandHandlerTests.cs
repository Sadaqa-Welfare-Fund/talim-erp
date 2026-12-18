using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Application.Features.Authorization.Commands.CreateRole;
using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Ardalis.Result;

namespace Talim.Erp.Identity.Application.UnitTests.Authorization;

public sealed class CreateRoleCommandHandlerTests
{
    [Fact]
    public async Task Creates_role_with_normalized_key()
    {
        var roleRepo = new Mock<IRoleRepository>();
        roleRepo.Setup(r => r.GetByKeyAsync("Partner-Manager", It.IsAny<CancellationToken>()))
            .ReturnsAsync((Role?)null);
        roleRepo.Setup(r => r.AddAsync(It.IsAny<Role>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Role r, CancellationToken _) => r);

        var handler = new CreateRoleCommandHandler(roleRepo.Object);

        var result = await handler.Handle(new CreateRoleCommand("Partner-Manager", "Manages partners"), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal("partner-manager", result.Value.Key);
        roleRepo.Verify(r => r.AddAsync(It.IsAny<Role>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Returns_Conflict_when_key_already_exists()
    {
        var existing = Role.Create("partner-manager", null);

        var roleRepo = new Mock<IRoleRepository>();
        roleRepo.Setup(r => r.GetByKeyAsync("partner-manager", It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);

        var handler = new CreateRoleCommandHandler(roleRepo.Object);

        var result = await handler.Handle(new CreateRoleCommand("partner-manager", "Duplicate"), CancellationToken.None);

        Assert.Equal(ResultStatus.Conflict, result.Status);
        roleRepo.Verify(r => r.AddAsync(It.IsAny<Role>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
