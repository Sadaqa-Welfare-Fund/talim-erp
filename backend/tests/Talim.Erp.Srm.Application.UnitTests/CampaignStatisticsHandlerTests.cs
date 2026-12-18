using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Campaigns.Mappers;
using Talim.Erp.Srm.Application.Features.Campaigns.Queries.GetCampaignStatistics;
using Talim.Erp.Srm.Domain.Campaigns.Enums;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// What the handler adds on top of the database's grouped count: the statuses with no rows, their order, and the
/// total derived from them. The repository is faked here — that the grouping counts the right rows is settled in
/// the infrastructure tests, against real Postgres.
/// </summary>
public class CampaignStatisticsHandlerTests
{
    private readonly Mock<ICampaignRepository> _repository = new();

    private GetCampaignStatisticsQueryHandler Handler(IReadOnlyDictionary<CampaignStatus, int> counts)
    {
        _repository
            .Setup(r => r.CountByStatusAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(counts);

        return new GetCampaignStatisticsQueryHandler(_repository.Object);
    }

    [Fact]
    public async Task Every_status_is_present_in_status_order_even_with_no_rows()
    {
        var handler = Handler(new Dictionary<CampaignStatus, int> { [CampaignStatus.Active] = 3 });

        var result = await handler.Handle(new GetCampaignStatisticsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            ["Draft", "Planned", "Active", "Completed", "Archived"],
            result.Value.ByStatus.Select(b => b.Id));
        Assert.Equal([0, 0, 3, 0, 0], result.Value.ByStatus.Select(b => b.Count));
    }

    [Fact]
    public async Task Each_bucket_carries_the_status_display_name()
    {
        var handler = Handler(new Dictionary<CampaignStatus, int>());

        var result = await handler.Handle(new GetCampaignStatisticsQuery(), CancellationToken.None);

        var buckets = result.Value.ByStatus.ToDictionary(b => b.Id, b => b.Name);
        Assert.Equal(CampaignStatus.Draft.DisplayName, buckets["Draft"]);
        Assert.Equal(CampaignStatus.Completed.DisplayName, buckets["Completed"]);
    }

    [Fact]
    public async Task Total_is_the_sum_of_the_buckets_and_counts_archived()
    {
        var handler = Handler(new Dictionary<CampaignStatus, int>
        {
            [CampaignStatus.Draft] = 3,
            [CampaignStatus.Active] = 12,
            [CampaignStatus.Archived] = 27,
        });

        var result = await handler.Handle(new GetCampaignStatisticsQuery(), CancellationToken.None);

        // 42, not 15: the list hides archived campaigns by default, statistics counts them, and the breakdown
        // keeps the narrower total derivable.
        Assert.Equal(42, result.Value.Total);
        Assert.Equal(result.Value.Total, result.Value.ByStatus.Sum(b => b.Count));
        Assert.Equal(27, result.Value.ByStatus.Single(b => b.Id == "Archived").Count);
    }

    [Fact]
    public async Task Empty_data_still_returns_every_status_at_zero()
    {
        var handler = Handler(new Dictionary<CampaignStatus, int>());

        var result = await handler.Handle(new GetCampaignStatisticsQuery(), CancellationToken.None);

        Assert.Equal(0, result.Value.Total);
        Assert.Equal(5, result.Value.ByStatus.Count);
        Assert.All(result.Value.ByStatus, b => Assert.Equal(0, b.Count));
    }

    [Fact]
    public void The_response_mapper_preserves_the_buckets()
    {
        var dto = new Application.DTOs.CampaignStatisticsDto(
            5, [new("Draft", "Draft", 2), new("Active", "Active", 3)]);

        var response = CampaignMappers.ToStatisticsResponse(dto);

        Assert.Equal(5, response.Total);
        Assert.Equal(["Draft", "Active"], response.ByStatus.Select(b => b.Id));
        Assert.Equal([2, 3], response.ByStatus.Select(b => b.Count));
    }
}
