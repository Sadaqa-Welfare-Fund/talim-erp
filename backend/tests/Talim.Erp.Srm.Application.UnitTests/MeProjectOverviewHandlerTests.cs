using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Me.Queries.GetMeProjectOverview;

namespace Talim.Erp.Srm.Application.UnitTests;

public class MeProjectOverviewHandlerTests
{
    private static readonly Guid Me = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly DateTimeOffset Now = new(2026, 8, 14, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Maps_repository_result_to_the_dto()
    {
        var repo = new Mock<IProjectRepository>();
        var endDate = Now.AddDays(5);
        repo
            .Setup(r => r.GetMineOverviewAsync(
                Me, Now, Now.AddDays(7), 5, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MineProjectOverview(
                Total: 6, Active: 4, Delayed: 2, DueSoonCount: 1,
                DueSoon: [new MineProjectDueSoonRow(
                    Guid.Parse("22222222-2222-2222-2222-222222222222"), "Water wells", endDate, "InProgress")]));

        var handler = new GetMeProjectOverviewQueryHandler(repo.Object);

        var result = await handler.Handle(
            new GetMeProjectOverviewQuery(Me, Now, Now.AddDays(7), 5), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(6, result.Value.Total);
        Assert.Equal(4, result.Value.Active);
        Assert.Equal(2, result.Value.Delayed);
        var row = Assert.Single(result.Value.DueSoon);
        Assert.Equal("Water wells", row.Title);
        Assert.Equal(endDate, row.EndDate);
        Assert.Equal("InProgress", row.Status);
    }
}
