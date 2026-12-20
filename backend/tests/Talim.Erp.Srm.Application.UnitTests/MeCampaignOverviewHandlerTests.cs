using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Me.Queries.GetMeCampaignOverview;

namespace Talim.Erp.Srm.Application.UnitTests;

public class MeCampaignOverviewHandlerTests
{
    private static readonly Guid Me = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly DateTimeOffset Now = new(2026, 8, 14, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Maps_repository_result_to_the_dto()
    {
        var repo = new Mock<ICampaignRepository>();
        var endDate = Now.AddDays(5);
        repo
            .Setup(r => r.GetMineOverviewAsync(Me, Now, Now.AddDays(7), 5, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MineCampaignOverview(
                Total: 6, Active: 4, Delayed: 2, DueSoonCount: 1,
                DueSoon: [new MineCampaignDueSoonRow(
                    Guid.Parse("22222222-2222-2222-2222-222222222222"), "Ramadan drive", endDate, "Active")]));

        var handler = new GetMeCampaignOverviewQueryHandler(repo.Object);

        var result = await handler.Handle(
            new GetMeCampaignOverviewQuery(Me, Now, Now.AddDays(7), 5), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(6, result.Value.Total);
        Assert.Equal(4, result.Value.Active);
        Assert.Equal(2, result.Value.Delayed);
        Assert.Equal(1, result.Value.DueSoonCount);
        var row = Assert.Single(result.Value.DueSoon);
        Assert.Equal("Ramadan drive", row.Name);
        Assert.Equal(endDate, row.EndDate);
        Assert.Equal("Active", row.Status);
    }
}
