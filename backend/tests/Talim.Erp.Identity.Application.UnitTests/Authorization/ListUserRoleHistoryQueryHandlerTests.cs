using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Application.Features.Authorization.Queries.ListUserRoleHistory;
using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Ardalis.Result;

namespace Talim.Erp.Identity.Application.UnitTests.Authorization;

public sealed class ListUserRoleHistoryQueryHandlerTests
{
    [Fact]
    public async Task Maps_entries_to_dtos()
    {
        var userId = Guid.NewGuid();
        var entries = new List<UserRoleAuditEntry>
        {
            UserRoleAuditEntry.Record(userId, Guid.NewGuid(), "partner-manager", UserRoleAuditEntry.Assigned, Guid.NewGuid(), DateTimeOffset.UtcNow),
            UserRoleAuditEntry.Record(userId, Guid.NewGuid(), "partner-manager", UserRoleAuditEntry.Revoked, null, DateTimeOffset.UtcNow.AddMinutes(-5)),
        };

        var repo = new Mock<IUserRoleAuditRepository>();
        repo.Setup(r => r.ListByUserIdAsync(userId, It.IsAny<CancellationToken>())).ReturnsAsync(entries);

        var handler = new ListUserRoleHistoryQueryHandler(repo.Object);

        var result = await handler.Handle(new ListUserRoleHistoryQuery(userId), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal(2, result.Value.Count);
        Assert.Equal(UserRoleAuditEntry.Assigned, result.Value[0].Action);
        Assert.Equal("partner-manager", result.Value[0].RoleKey);
        Assert.Null(result.Value[1].ActorUserId);
    }

    [Fact]
    public async Task Empty_history_returns_empty()
    {
        var repo = new Mock<IUserRoleAuditRepository>();
        repo.Setup(r => r.ListByUserIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);

        var handler = new ListUserRoleHistoryQueryHandler(repo.Object);

        var result = await handler.Handle(new ListUserRoleHistoryQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Empty(result.Value);
    }
}
