using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Application.Features.Authorization.Commands.DeleteRole;
using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Talim.Erp.SharedKernel.Behaviors;
using Ardalis.Result;
using Microsoft.Extensions.Options;
using AuthorizationOptions = Talim.Erp.Identity.Infrastructure.Options.AuthorizationOptions;

namespace Talim.Erp.Identity.Application.UnitTests.Authorization;

public sealed class DeleteRoleCommandHandlerTests
{
    private const string Bootstrap = "platform-admin";

    private static (DeleteRoleCommandHandler handler, Mock<IRoleRepository> roleRepo, AuthzMapVersion version, Mock<IAuthzCacheInvalidator> cache, PostCommitActions postCommit)
        Build(Role? role, bool assigned)
    {
        var roleRepo = new Mock<IRoleRepository>();
        roleRepo.Setup(r => r.GetByKeyAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(role);

        var urRepo = new Mock<IUserRoleRepository>();
        urRepo.Setup(r => r.AnyByRoleIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(assigned);

        var version = AuthzMapVersion.Initial();
        var versionRepo = new Mock<IAuthzMapVersionRepository>();
        versionRepo.Setup(r => r.GetTrackedAsync(It.IsAny<CancellationToken>())).ReturnsAsync(version);

        var cache = new Mock<IAuthzCacheInvalidator>();
        cache.Setup(c => c.InvalidateAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        var postCommit = new PostCommitActions();

        var options = new OptionsWrapper<AuthorizationOptions>(new AuthorizationOptions { BootstrapAdminRole = Bootstrap });

        var handler = new DeleteRoleCommandHandler(
            roleRepo.Object, urRepo.Object, versionRepo.Object, cache.Object, postCommit, options);
        return (handler, roleRepo, version, cache, postCommit);
    }

    [Fact]
    public async Task Deletes_unused_role_and_bumps_version()
    {
        var role = Role.Create("partner-manager", null);
        var (handler, roleRepo, version, cache, postCommit) = Build(role, assigned: false);

        var result = await handler.Handle(new DeleteRoleCommand("partner-manager"), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        roleRepo.Verify(r => r.DeleteAsync(role, It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(1, version.Version);
        foreach (var action in postCommit.Drain()) await action(CancellationToken.None);
        cache.Verify(c => c.InvalidateAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Forbidden_for_bootstrap_role()
    {
        var role = Role.Create(Bootstrap, null);
        var (handler, roleRepo, _, _, _) = Build(role, assigned: false);

        var result = await handler.Handle(new DeleteRoleCommand(Bootstrap), CancellationToken.None);

        Assert.Equal(ResultStatus.Forbidden, result.Status);
        roleRepo.Verify(r => r.DeleteAsync(It.IsAny<Role>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Conflict_when_role_is_assigned()
    {
        var role = Role.Create("partner-manager", null);
        var (handler, roleRepo, _, _, _) = Build(role, assigned: true);

        var result = await handler.Handle(new DeleteRoleCommand("partner-manager"), CancellationToken.None);

        Assert.Equal(ResultStatus.Conflict, result.Status);
        roleRepo.Verify(r => r.DeleteAsync(It.IsAny<Role>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task NotFound_when_role_missing()
    {
        var (handler, _, _, _, _) = Build(role: null, assigned: false);

        var result = await handler.Handle(new DeleteRoleCommand("ghost"), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }
}
