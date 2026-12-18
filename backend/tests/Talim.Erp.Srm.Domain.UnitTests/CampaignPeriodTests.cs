using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;

namespace Talim.Erp.Srm.Domain.UnitTests;

public class CampaignPeriodTests
{
    private static readonly DateTimeOffset Jan = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Feb = new(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_StartBeforeEnd_Succeeds()
    {
        var period = CampaignPeriod.Create(Jan, Feb);

        Assert.Equal(Jan, period.StartDate);
        Assert.Equal(Feb, period.EndDate);
    }

    [Fact]
    public void Create_StartEqualsEnd_Succeeds()
    {
        var period = CampaignPeriod.Create(Jan, Jan);

        Assert.Equal(Jan, period.StartDate);
    }

    [Fact]
    public void Create_StartAfterEnd_Throws()
    {
        Assert.Throws<ArgumentException>(() => CampaignPeriod.Create(Feb, Jan));
    }

    [Fact]
    public void TryCreate_StartAfterEnd_ReturnsFalse()
    {
        Assert.False(CampaignPeriod.TryCreate(Feb, Jan, out var period));
        Assert.Null(period);
    }

    [Fact]
    public void TryCreate_Valid_ReturnsTrueWithValue()
    {
        Assert.True(CampaignPeriod.TryCreate(Jan, Feb, out var period));
        Assert.NotNull(period);
        Assert.Equal(Feb, period.EndDate);
    }

    [Fact]
    public void Equality_IsByValue()
    {
        Assert.Equal(CampaignPeriod.Create(Jan, Feb), CampaignPeriod.Create(Jan, Feb));
        Assert.NotEqual(CampaignPeriod.Create(Jan, Feb), CampaignPeriod.Create(Jan, Jan));
    }
}
