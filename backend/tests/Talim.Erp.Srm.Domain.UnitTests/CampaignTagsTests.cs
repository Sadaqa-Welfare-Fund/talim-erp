using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using CampaignAggregate = Talim.Erp.Srm.Domain.Campaigns.Aggregates.Campaign;

namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>
/// Campaign carries tags through the shared tag core, like Contact and Partner: full replace, normalized, diffed.
/// These pin the wiring — the rules themselves are <c>TagLinksTests</c>'.
/// </summary>
public class CampaignTagsTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static CampaignAggregate NewCampaign() =>
        CampaignAggregate.Create(
            "Winter Appeal",
            Now,
            Guid.NewGuid(),
            CampaignPeriod.Create(new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero)));

    [Fact]
    public void NewCampaign_HasNoTags()
    {
        var campaign = NewCampaign();

        Assert.Empty(campaign.Tags);
        Assert.Empty(campaign.TagIds);
    }

    [Fact]
    public void SetTags_ReplacesTheWholeSet()
    {
        var campaign = NewCampaign();
        var second = Guid.NewGuid();

        campaign.SetTags([Guid.NewGuid()]);
        campaign.SetTags([second]);

        Assert.Equal([second], campaign.TagIds);
    }

    [Fact]
    public void SetTags_DeDuplicatesAndDropsEmptyIds()
    {
        var campaign = NewCampaign();
        var tagId = Guid.NewGuid();

        campaign.SetTags([tagId, tagId, Guid.Empty]);

        Assert.Equal([tagId], campaign.TagIds);
    }

    [Fact]
    public void SetTags_LeavesHeldLinksUntouched()
    {
        var campaign = NewCampaign();
        var kept = Guid.NewGuid();
        campaign.SetTags([kept]);
        var held = campaign.Tags.Single();

        campaign.SetTags([kept, Guid.NewGuid()]);

        Assert.Same(held, campaign.Tags.Single(t => t.TagId == kept));
    }

    [Fact]
    public void SetTags_WithNothing_ClearsThem()
    {
        var campaign = NewCampaign();
        campaign.SetTags([Guid.NewGuid()]);

        campaign.SetTags(null);

        Assert.Empty(campaign.Tags);
    }
}
