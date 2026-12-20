using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Application.Features.Authorization.Commands.UpdatePermission;
using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Ardalis.Result;

namespace Talim.Erp.Identity.Application.UnitTests.Authorization;

public sealed class UpdatePermissionCommandHandlerTests
{
    [Fact]
    public async Task Updates_non_system_description()
    {
        var perm = Permission.Create("cms.read", "old", isSystem: false);
        var repo = new Mock<IPermissionRepository>();
        repo.Setup(r => r.GetByIdAsync<Guid>(perm.Id, It.IsAny<CancellationToken>())).ReturnsAsync(perm);

        var handler = new UpdatePermissionCommandHandler(repo.Object);
        var result = await handler.Handle(new UpdatePermissionCommand(perm.Id, "new"), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal("new", perm.Description);
    }

    [Fact]
    public async Task Forbidden_for_system_permission()
    {
        var perm = Permission.Create("authz.read", "sys", isSystem: true);
        var repo = new Mock<IPermissionRepository>();
        repo.Setup(r => r.GetByIdAsync<Guid>(perm.Id, It.IsAny<CancellationToken>())).ReturnsAsync(perm);

        var handler = new UpdatePermissionCommandHandler(repo.Object);
        var result = await handler.Handle(new UpdatePermissionCommand(perm.Id, "new"), CancellationToken.None);

        Assert.Equal(ResultStatus.Forbidden, result.Status);
        Assert.Equal("sys", perm.Description); // unchanged
    }

    [Fact]
    public async Task Returns_NotFound_when_missing()
    {
        var repo = new Mock<IPermissionRepository>();
        repo.Setup(r => r.GetByIdAsync<Guid>(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync((Permission?)null);

        var handler = new UpdatePermissionCommandHandler(repo.Object);
        var result = await handler.Handle(new UpdatePermissionCommand(Guid.NewGuid(), "x"), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }
}
