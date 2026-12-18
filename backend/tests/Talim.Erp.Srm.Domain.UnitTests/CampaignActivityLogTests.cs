using Talim.Erp.Srm.Domain.Campaigns.Aggregates;

namespace Talim.Erp.Srm.Domain.UnitTests;

public class CampaignActivityLogTests
{
    private static readonly DateTimeOffset Occurred = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_SetsFields_FromTheEvent()
    {
        var campaignId = Guid.NewGuid();

        var log = CampaignActivityLog.Create(campaignId, "Completed", "Campaign completed.", Occurred);

        Assert.NotEqual(Guid.Empty, log.Id);
        Assert.Equal(campaignId, log.CampaignId);
        Assert.Equal("Completed", log.Action);
        Assert.Equal("Campaign completed.", log.Description);
        Assert.Equal(Occurred, log.OccurredOnUtc);
    }

    [Fact]
    public void Create_TruncatesOverLongDescription()
    {
        var longText = new string('x', 900);

        var log = CampaignActivityLog.Create(Guid.NewGuid(), "Created", longText, Occurred);

        Assert.Equal(500, log.Description.Length);
    }

    [Fact]
    public void Create_EmptyCampaignId_Rejected()
    {
        Assert.ThrowsAny<ArgumentException>(
            () => CampaignActivityLog.Create(Guid.Empty, "Created", "x", Occurred));
    }

    [Fact]
    public void Create_BlankAction_Rejected()
    {
        Assert.ThrowsAny<ArgumentException>(
            () => CampaignActivityLog.Create(Guid.NewGuid(), "   ", "x", Occurred));
    }
}
