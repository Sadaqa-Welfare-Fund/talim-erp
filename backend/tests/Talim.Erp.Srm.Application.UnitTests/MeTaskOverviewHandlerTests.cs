using Ardalis.Result;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Me.Queries.GetMeTaskOverview;

namespace Talim.Erp.Srm.Application.UnitTests;

public class MeTaskOverviewHandlerTests
{
    private static readonly Guid Me = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly DateTimeOffset Now = new(2026, 8, 14, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Maps_repository_result_to_the_dto()
    {
        var repo = new Mock<ITaskRepository>();
        var dueAt = Now.AddDays(2);
        var overdueAt = Now.AddDays(-3);
        repo
            .Setup(r => r.GetMineOverviewAsync(
                Me, Now, Now.AddDays(7), 5, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MineTaskOverview(
                Open: 4, Overdue: 1, Blocked: 2, DueSoonCount: 1,
                DueSoon: [new MineTaskDueSoonRow(
                    Guid.Parse("11111111-1111-1111-1111-111111111111"), "Call partner", dueAt, "High", "Pending")],
                OverdueItems: [new MineTaskDueSoonRow(
                    Guid.Parse("22222222-2222-2222-2222-222222222222"), "Follow up invoice", overdueAt, "Urgent", "Overdue")]));

        var handler = new GetMeTaskOverviewQueryHandler(repo.Object);

        var result = await handler.Handle(
            new GetMeTaskOverviewQuery(Me, Now, Now.AddDays(7), 5), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(4, result.Value.Open);
        Assert.Equal(1, result.Value.Overdue);
        Assert.Equal(2, result.Value.Blocked);
        Assert.Equal(1, result.Value.DueSoonCount);
        var row = Assert.Single(result.Value.DueSoon);
        Assert.Equal("Call partner", row.Title);
        Assert.Equal("High", row.Priority);
        Assert.Equal(dueAt, row.DueAt);
        var overdueRow = Assert.Single(result.Value.OverdueItems);
        Assert.Equal(Guid.Parse("22222222-2222-2222-2222-222222222222"), overdueRow.Id);
        Assert.Equal("Follow up invoice", overdueRow.Title);
        Assert.Equal("Urgent", overdueRow.Priority);
    }
}
