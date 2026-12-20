using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Application.Contracts.Services;
using Talim.Erp.Identity.Application.Features.Authorization.Commands.AssignUserRole;
using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.Identity.Domain.ValueObjects;
using Talim.Erp.SharedKernel.Identity;
using Ardalis.Result;

namespace Talim.Erp.Identity.Application.UnitTests.Authorization;

public sealed class AssignUserRoleCommandHandlerTests
{
    private static readonly Guid ActorId = Guid.NewGuid();

    private static User SampleUser()
        => User.Create(ExternalUserId.From(Guid.NewGuid().ToString()), "jdoe", null, null, null, DateTimeOffset.UtcNow);

    private static (AssignUserRoleCommandHandler handler, Mock<IUserRoleRepository> ur, Mock<IUserRoleAuditRepository> audit) Build(
        Mock<IUserRepository> userRepo, Mock<IRoleRepository> roleRepo, Mock<IUserRoleRepository> urRepo)
    {
        var audit = new Mock<IUserRoleAuditRepository>();
        var currentUser = new Mock<ICurrentUserContext>();
        currentUser.Setup(c => c.LocalUserId).Returns(ActorId);

        var handler = new AssignUserRoleCommandHandler(
            userRepo.Object, roleRepo.Object, urRepo.Object, audit.Object, currentUser.Object, TimeProvider.System);
        return (handler, urRepo, audit);
    }

    [Fact]
    public async Task Assigns_new_role_and_audits()
    {
        var userId = Guid.NewGuid();
        var role = Role.Create("partner-manager", null);

        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(r => r.GetByIdAsync(userId, It.IsAny<CancellationToken>())).ReturnsAsync(SampleUser());
        var roleRepo = new Mock<IRoleRepository>();
        roleRepo.Setup(r => r.GetByKeyAsync("partner-manager", It.IsAny<CancellationToken>())).ReturnsAsync(role);
        var urRepo = new Mock<IUserRoleRepository>();
        urRepo.Setup(r => r.GetAsync(userId, role.Id, It.IsAny<CancellationToken>())).ReturnsAsync((UserRole?)null);
        urRepo.Setup(r => r.AddAsync(It.IsAny<UserRole>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((UserRole ur, CancellationToken _) => ur);

        var (handler, _, audit) = Build(userRepo, roleRepo, urRepo);

        var result = await handler.Handle(new AssignUserRoleCommand(userId, "partner-manager"), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        urRepo.Verify(r => r.AddAsync(It.IsAny<UserRole>(), It.IsAny<CancellationToken>()), Times.Once);
        audit.Verify(a => a.Add(It.Is<UserRoleAuditEntry>(
            e => e.Action == UserRoleAuditEntry.Assigned && e.RoleKey == "partner-manager" && e.ActorUserId == ActorId)), Times.Once);
    }

    [Fact]
    public async Task Idempotent_assign_audits_nothing()
    {
        var userId = Guid.NewGuid();
        var role = Role.Create("partner-manager", null);

        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(r => r.GetByIdAsync(userId, It.IsAny<CancellationToken>())).ReturnsAsync(SampleUser());
        var roleRepo = new Mock<IRoleRepository>();
        roleRepo.Setup(r => r.GetByKeyAsync("partner-manager", It.IsAny<CancellationToken>())).ReturnsAsync(role);
        var urRepo = new Mock<IUserRoleRepository>();
        urRepo.Setup(r => r.GetAsync(userId, role.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(UserRole.Create(userId, role.Id));

        var (handler, _, audit) = Build(userRepo, roleRepo, urRepo);

        var result = await handler.Handle(new AssignUserRoleCommand(userId, "partner-manager"), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        urRepo.Verify(r => r.AddAsync(It.IsAny<UserRole>(), It.IsAny<CancellationToken>()), Times.Never);
        audit.Verify(a => a.Add(It.IsAny<UserRoleAuditEntry>()), Times.Never);
    }

    [Fact]
    public async Task Returns_NotFound_when_user_missing()
    {
        var userId = Guid.NewGuid();
        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(r => r.GetByIdAsync(userId, It.IsAny<CancellationToken>())).ReturnsAsync((User?)null);
        var roleRepo = new Mock<IRoleRepository>();
        var urRepo = new Mock<IUserRoleRepository>();

        var (handler, _, audit) = Build(userRepo, roleRepo, urRepo);

        var result = await handler.Handle(new AssignUserRoleCommand(userId, "partner-manager"), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
        audit.Verify(a => a.Add(It.IsAny<UserRoleAuditEntry>()), Times.Never);
    }

    [Fact]
    public async Task Returns_NotFound_when_role_missing()
    {
        var userId = Guid.NewGuid();
        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(r => r.GetByIdAsync(userId, It.IsAny<CancellationToken>())).ReturnsAsync(SampleUser());
        var roleRepo = new Mock<IRoleRepository>();
        roleRepo.Setup(r => r.GetByKeyAsync("ghost", It.IsAny<CancellationToken>())).ReturnsAsync((Role?)null);
        var urRepo = new Mock<IUserRoleRepository>();

        var (handler, _, audit) = Build(userRepo, roleRepo, urRepo);

        var result = await handler.Handle(new AssignUserRoleCommand(userId, "ghost"), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
        audit.Verify(a => a.Add(It.IsAny<UserRoleAuditEntry>()), Times.Never);
    }

    [Fact]
    public async Task Returns_Conflict_when_user_is_inactive()
    {
        var userId = Guid.NewGuid();
        var inactive = SampleUser();
        inactive.Deactivate();
        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(r => r.GetByIdAsync(userId, It.IsAny<CancellationToken>())).ReturnsAsync(inactive);
        var roleRepo = new Mock<IRoleRepository>();
        var urRepo = new Mock<IUserRoleRepository>();

        var (handler, _, audit) = Build(userRepo, roleRepo, urRepo);

        var result = await handler.Handle(new AssignUserRoleCommand(userId, "partner-manager"), CancellationToken.None);

        Assert.Equal(ResultStatus.Conflict, result.Status);
        Assert.Equal([UserLifecycleMessages.ReactivateBeforeAssign], result.Errors);
        urRepo.Verify(r => r.AddAsync(It.IsAny<UserRole>(), It.IsAny<CancellationToken>()), Times.Never);
        audit.Verify(a => a.Add(It.IsAny<UserRoleAuditEntry>()), Times.Never);
    }
}
