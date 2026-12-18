using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Application.Contracts.Services;
using Talim.Erp.Identity.Application.Features.Authorization.Commands.RevokeUserRole;
using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Talim.Erp.SharedKernel.Identity;
using Ardalis.Result;
using AuthzPermissions = Talim.Erp.Identity.Abstractions.Authorization.Permissions;

namespace Talim.Erp.Identity.Application.UnitTests.Authorization;

public sealed class RevokeUserRoleCommandHandlerTests
{
    private static readonly Guid ActorId = Guid.NewGuid();

    private static (RevokeUserRoleCommandHandler handler, Mock<IUserRoleAuditRepository> audit) Build(
        Mock<IUserRoleRepository> urRepo, Role? role)
    {
        var roleRepo = new Mock<IRoleRepository>();
        roleRepo.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(role);
        var audit = new Mock<IUserRoleAuditRepository>();
        var currentUser = new Mock<ICurrentUserContext>();
        currentUser.Setup(c => c.LocalUserId).Returns(ActorId);

        var handler = new RevokeUserRoleCommandHandler(
            urRepo.Object, roleRepo.Object, audit.Object, currentUser.Object, TimeProvider.System);
        return (handler, audit);
    }

    [Fact]
    public async Task Removes_held_role_and_audits()
    {
        var userId = Guid.NewGuid();
        var role = Role.Create("partner-manager", null);
        var assignment = UserRole.Create(userId, role.Id);

        var urRepo = new Mock<IUserRoleRepository>();
        urRepo.Setup(r => r.GetAsync(userId, role.Id, It.IsAny<CancellationToken>())).ReturnsAsync(assignment);

        var (handler, audit) = Build(urRepo, role);

        var result = await handler.Handle(new RevokeUserRoleCommand(userId, role.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        urRepo.Verify(r => r.DeleteAsync(assignment, It.IsAny<CancellationToken>()), Times.Once);
        audit.Verify(a => a.Add(It.Is<UserRoleAuditEntry>(
            e => e.Action == UserRoleAuditEntry.Revoked && e.RoleKey == "partner-manager" && e.ActorUserId == ActorId)), Times.Once);
    }

    [Fact]
    public async Task Noop_revoke_audits_nothing()
    {
        var userId = Guid.NewGuid();
        var roleId = Guid.NewGuid();

        var urRepo = new Mock<IUserRoleRepository>();
        urRepo.Setup(r => r.GetAsync(userId, roleId, It.IsAny<CancellationToken>())).ReturnsAsync((UserRole?)null);

        var (handler, audit) = Build(urRepo, role: null);

        var result = await handler.Handle(new RevokeUserRoleCommand(userId, roleId), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        urRepo.Verify(r => r.DeleteAsync(It.IsAny<UserRole>(), It.IsAny<CancellationToken>()), Times.Never);
        audit.Verify(a => a.Add(It.IsAny<UserRoleAuditEntry>()), Times.Never);
    }

    [Fact]
    public async Task Revoking_the_last_access_managers_only_granting_role_is_Conflict()
    {
        var userId = Guid.NewGuid();
        var role = Role.Create("platform-admin", null);
        var urRepo = new Mock<IUserRoleRepository>();
        urRepo.Setup(r => r.GetAsync(userId, role.Id, It.IsAny<CancellationToken>())).ReturnsAsync(UserRole.Create(userId, role.Id));
        urRepo.Setup(r => r.IsLastActiveHolderAsync(userId, AuthzPermissions.AuthzManage, role.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var (handler, audit) = Build(urRepo, role);

        var result = await handler.Handle(new RevokeUserRoleCommand(userId, role.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Conflict, result.Status);
        Assert.Equal([UserLifecycleMessages.LastAccessManager], result.Errors);
        urRepo.Verify(r => r.DeleteAsync(It.IsAny<UserRole>(), It.IsAny<CancellationToken>()), Times.Never);
        audit.Verify(a => a.Add(It.IsAny<UserRoleAuditEntry>()), Times.Never);
    }
}
