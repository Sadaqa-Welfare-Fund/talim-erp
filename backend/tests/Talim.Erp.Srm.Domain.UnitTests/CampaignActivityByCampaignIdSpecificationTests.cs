using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Campaigns.Specifications;

namespace Talim.Erp.Srm.Domain.UnitTests;

public class CampaignActivityByCampaignIdSpecificationTests
{
    private static readonly DateTimeOffset Base = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static CampaignActivityLog Log(Guid campaignId, string action, int hourOffset) =>
        CampaignActivityLog.Create(campaignId, action, action, Base.AddHours(hourOffset));

    [Fact]
    public void OrdersNewestFirst_ScopedToTheCampaign()
    {
        var campaign = Guid.NewGuid();
        var other = Guid.NewGuid();

        var source = new[]
        {
            Log(campaign, "Created", 0),
            Log(campaign, "Activated", 2),
            Log(campaign, "Planned", 1),
            Log(other, "Created", 3), // different campaign — must be excluded
        };

        var result = new CampaignActivityByCampaignIdSpecification(campaign, pageNumber: 1, pageSize: 20)
            .Evaluate(source)
            .ToList();

        Assert.Equal(["Activated", "Planned", "Created"], result.Select(l => l.Action));
    }

    [Fact]
    public void PageWindow_IsApplied()
    {
        var campaign = Guid.NewGuid();
        var source = Enumerable.Range(0, 5).Select(i => Log(campaign, $"A{i}", i)).ToArray();

        var page = new CampaignActivityByCampaignIdSpecification(campaign, pageNumber: 1, pageSize: 2)
            .Evaluate(source)
            .ToList();

        Assert.Equal(["A4", "A3"], page.Select(l => l.Action));
    }
}
