using Talim.Erp.Srm.Domain.Campaigns.Enums;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using CampaignAggregate = Talim.Erp.Srm.Domain.Campaigns.Aggregates.Campaign;

namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>
/// The campaign "delayed" rule as the aggregate evaluates it: past its end date and not in a terminal status
/// (Completed/Archived). Pre-active statuses (Draft/Planned) count — the dashboard KPIs use the same terminal set.
/// </summary>
public class CampaignDelayedTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);

    private static CampaignAggregate EndingAt(DateTimeOffset endDate, CampaignStatus? status = null) =>
        CampaignAggregate.Create(
            "Winter Appeal", Now, Guid.NewGuid(), CampaignPeriod.Create(endDate.AddDays(-30), endDate), status);

    private static CampaignAggregate PastEnd(CampaignStatus? status = null) => EndingAt(Now.AddDays(-1), status);

    [Fact]
    public void A_past_end_active_campaign_is_delayed()
    {
        Assert.True(PastEnd(CampaignStatus.Active).IsDelayed(Now));
    }

    [Fact]
    public void A_past_end_draft_campaign_is_delayed()
    {
        Assert.True(PastEnd().IsDelayed(Now));
    }

    [Fact]
    public void A_past_end_planned_campaign_is_delayed()
    {
        var campaign = PastEnd();
        campaign.Plan(Now);

        Assert.True(campaign.IsDelayed(Now));
    }

    [Fact]
    public void A_future_end_campaign_is_not_delayed()
    {
        Assert.False(EndingAt(Now.AddDays(1), CampaignStatus.Active).IsDelayed(Now));
    }

    /// <summary>The boundary is strict: a campaign ending at exactly this instant has not passed its end.</summary>
    [Fact]
    public void A_campaign_ending_exactly_now_is_not_delayed()
    {
        Assert.False(EndingAt(Now, CampaignStatus.Active).IsDelayed(Now));
    }

    [Fact]
    public void A_completed_campaign_is_never_delayed()
    {
        var campaign = PastEnd(CampaignStatus.Active);
        campaign.Complete(Now);

        Assert.False(campaign.IsDelayed(Now));
    }

    [Fact]
    public void An_archived_campaign_is_never_delayed()
    {
        var campaign = PastEnd(CampaignStatus.Active);
        campaign.Archive(Now);

        Assert.False(campaign.IsDelayed(Now));
    }
}
