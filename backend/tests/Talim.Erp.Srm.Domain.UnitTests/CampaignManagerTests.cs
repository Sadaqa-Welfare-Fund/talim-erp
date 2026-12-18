using Talim.Erp.Srm.Domain.Campaigns.Enums;
using Talim.Erp.Srm.Domain.Campaigns.Events;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using CampaignAggregate = Talim.Erp.Srm.Domain.Campaigns.Aggregates.Campaign;

namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>
/// The manager-assignment gate: only a genuine assignment to a real user announces itself. Clearing, keeping
/// the same manager, and an empty Guid are all silent — an empty Guid is not a reference, and without that
/// leg of the gate a caller could mint a `ManagerAssigned` log row whose notification the pair builder then
/// silently swallows.
/// </summary>
public class CampaignManagerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly CampaignPeriod Period =
        CampaignPeriod.Create(new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));

    private static CampaignAggregate Create() =>
        CampaignAggregate.Create("Winter Appeal", Now, Guid.NewGuid(), Period);

    [Fact]
    public void SetManager_AssigningARealUser_RaisesWithTheFullPayload()
    {
        var campaign = Create();
        var manager = Guid.NewGuid();

        campaign.SetManager(manager, Now);

        var assigned = Assert.Single(campaign.DomainEvents.OfType<CampaignManagerAssignedDomainEvent>());
        Assert.Equal(campaign.Id, assigned.CampaignId);
        Assert.Equal(Now, assigned.OccurredOnUtc);
        Assert.Null(assigned.PreviousManagerUserId);
        Assert.Equal(manager, assigned.NewManagerUserId);
        Assert.Equal("Winter Appeal", assigned.Name);
        Assert.Equal(manager, campaign.ManagerUserId);
    }

    [Fact]
    public void SetManager_ChangingTheManager_CarriesPreviousAndNew()
    {
        var campaign = Create();
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        campaign.SetManager(first, Now);

        campaign.SetManager(second, Now);

        var events = campaign.DomainEvents.OfType<CampaignManagerAssignedDomainEvent>().ToList();
        Assert.Equal(2, events.Count);
        Assert.Equal(first, events[1].PreviousManagerUserId);
        Assert.Equal(second, events[1].NewManagerUserId);
    }

    [Fact]
    public void SetManager_KeepingTheSameManager_RaisesNothingMore()
    {
        var campaign = Create();
        var manager = Guid.NewGuid();
        campaign.SetManager(manager, Now);

        campaign.SetManager(manager, Now);

        Assert.Single(campaign.DomainEvents.OfType<CampaignManagerAssignedDomainEvent>());
    }

    [Fact]
    public void SetManager_Clearing_IsSilent()
    {
        var campaign = Create();
        var manager = Guid.NewGuid();
        campaign.SetManager(manager, Now);

        campaign.SetManager(null, Now);

        Assert.Null(campaign.ManagerUserId);
        Assert.Single(campaign.DomainEvents.OfType<CampaignManagerAssignedDomainEvent>());
    }

    [Fact]
    public void SetManager_EmptyGuid_RaisesNothing()
    {
        var campaign = Create();

        campaign.SetManager(Guid.Empty, Now);

        Assert.Empty(campaign.DomainEvents.OfType<CampaignManagerAssignedDomainEvent>());
    }
}
