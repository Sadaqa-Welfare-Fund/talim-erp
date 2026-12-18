using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Projects.ValueObjects;
using ProjectAggregate = Talim.Erp.Srm.Domain.Projects.Aggregates.Project;

namespace Talim.Erp.Srm.Domain.UnitTests;

public class ProjectEditTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly ProjectPeriod Period =
        ProjectPeriod.Create(new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));

    private static ProjectAggregate New() => ProjectAggregate.Create(
        "Original", "2026-RAM-YEM-01", 2026, 1, Now, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        Period, ProjectPriority.Low, Guid.NewGuid(), 1.5m, cityId: Guid.NewGuid(), targetQty: 100, beneficiaryCount: 400);

    [Fact]
    public void SetDetails_ReplacesTheEditableSlice()
    {
        var p = New();
        var mgr = Guid.NewGuid();
        var newPartner = Guid.NewGuid();
        var newCity = Guid.NewGuid();
        p.SetDetails("New Title", ProjectPriority.Urgent, newPartner, newCity, "New desc", mgr, 250, 900, Now);

        Assert.Equal("New Title", p.Title);
        Assert.Equal(ProjectPriority.Urgent, p.Priority);
        Assert.Equal(newPartner, p.PartnerId);
        Assert.Equal(newCity, p.CityId);
        Assert.Equal("New desc", p.Description);
        Assert.Equal(mgr, p.ManagerUserId);
        Assert.Equal(250, p.TargetQty);
        Assert.Equal(900, p.BeneficiaryCount);
    }

    [Fact]
    public void SetDetails_LeavesIdentityStatusCodeFeedingAndMoneyUntouched()
    {
        var p = New();
        var (code, seq, status, type, campaign, country, currency, rate, start) =
            (p.Code, p.SequenceInCampaign, p.Status, p.ProjectTypeId, p.CampaignId, p.CountryId,
             p.CurrencyId, p.ExchangeRateToBase, p.Period.StartDate);

        p.SetDetails("Changed", ProjectPriority.High, Guid.NewGuid(), null, null, null, null, null, Now);

        Assert.Equal(code, p.Code);
        Assert.Equal(seq, p.SequenceInCampaign);
        Assert.Equal(status, p.Status);
        Assert.Equal(type, p.ProjectTypeId);
        Assert.Equal(campaign, p.CampaignId);
        Assert.Equal(country, p.CountryId);
        Assert.Equal(currency, p.CurrencyId);
        Assert.Equal(rate, p.ExchangeRateToBase);
        Assert.Equal(start, p.Period.StartDate);
        // omitted optionals cleared
        Assert.Null(p.CityId);
        Assert.Null(p.TargetQty);
    }

    [Fact]
    public void SetDetails_BlankTitle_Rejected()
    {
        var p = New();
        Assert.ThrowsAny<ArgumentException>(() =>
            p.SetDetails("  ", ProjectPriority.Low, Guid.NewGuid(), null, null, null, null, null, Now));
    }

    [Fact]
    public void SetDetails_EmptyPartner_Rejected()
    {
        var p = New();
        Assert.ThrowsAny<ArgumentException>(() =>
            p.SetDetails("T", ProjectPriority.Low, Guid.Empty, null, null, null, null, null, Now));
    }
}
