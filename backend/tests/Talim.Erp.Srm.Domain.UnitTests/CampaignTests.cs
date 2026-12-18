using Talim.Erp.SharedKernel.Exceptions;
using Talim.Erp.Srm.Domain.Campaigns.Enums;
using Talim.Erp.Srm.Domain.Campaigns.Events;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using CampaignAggregate = Talim.Erp.Srm.Domain.Campaigns.Aggregates.Campaign;

namespace Talim.Erp.Srm.Domain.UnitTests;

public class CampaignTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly CampaignPeriod Period =
        CampaignPeriod.Create(new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));

    private static CampaignAggregate Create(CampaignStatus? status = null) =>
        CampaignAggregate.Create("Winter Appeal", Now, Guid.NewGuid(), Period, status);

    [Fact]
    public void Create_DefaultsToDraft_TrimsName_RaisesEvent()
    {
        var campaign = CampaignAggregate.Create("  Winter Appeal  ", Now, Guid.NewGuid(), Period);

        Assert.Equal("Winter Appeal", campaign.Name);
        Assert.Equal(CampaignStatus.Draft, campaign.Status);
        Assert.Contains(campaign.DomainEvents, e => e is CampaignCreatedDomainEvent);
    }

    [Fact]
    public void Create_ActiveInitialStatus_Allowed()
    {
        Assert.Equal(CampaignStatus.Active, Create(CampaignStatus.Active).Status);
    }

    [Theory]
    [MemberData(nameof(NonBirthStatuses))]
    public void Create_NonBirthStatus_Throws(CampaignStatus status)
    {
        Assert.Throws<BusinessRuleViolationException>(() => Create(status));
    }

    public static IEnumerable<object[]> NonBirthStatuses() =>
    [
        [CampaignStatus.Planned],
        [CampaignStatus.Completed],
        [CampaignStatus.Archived],
    ];

    [Fact]
    public void Plan_FromDraft_MovesToPlanned()
    {
        var campaign = Create();
        campaign.Plan(Now);
        Assert.Equal(CampaignStatus.Planned, campaign.Status);
    }

    [Fact]
    public void Activate_FromDraft_Directly_IsLegal()
    {
        var campaign = Create();
        campaign.Activate(Now);
        Assert.Equal(CampaignStatus.Active, campaign.Status);
    }

    [Fact]
    public void Activate_FromPlanned_MovesToActive()
    {
        var campaign = Create();
        campaign.Plan(Now);
        campaign.Activate(Now);
        Assert.Equal(CampaignStatus.Active, campaign.Status);
    }

    [Fact]
    public void Complete_FromActive_ThenReopen_ReturnsToActive()
    {
        var campaign = Create(CampaignStatus.Active);
        campaign.Complete(Now);
        Assert.Equal(CampaignStatus.Completed, campaign.Status);

        campaign.Reopen(Now);
        Assert.Equal(CampaignStatus.Active, campaign.Status);
    }

    [Fact]
    public void Archive_FromAnyState_IsUnconditional_ThenRestoreToActive()
    {
        var campaign = Create(CampaignStatus.Active);
        campaign.Complete(Now);

        campaign.Archive(Now);
        Assert.Equal(CampaignStatus.Archived, campaign.Status);

        campaign.Restore(Now);
        Assert.Equal(CampaignStatus.Active, campaign.Status);
    }

    [Fact]
    public void Archive_WhenAlreadyArchived_Throws()
    {
        var campaign = Create();
        campaign.Archive(Now);
        Assert.Throws<BusinessRuleViolationException>(() => campaign.Archive(Now));
    }

    [Fact]
    public void Complete_FromDraft_IsIllegal()
    {
        Assert.Throws<BusinessRuleViolationException>(() => Create().Complete(Now));
    }

    [Fact]
    public void Reopen_FromActive_IsIllegal()
    {
        Assert.Throws<BusinessRuleViolationException>(() => Create(CampaignStatus.Active).Reopen(Now));
    }

    [Fact]
    public void Plan_FromActive_IsIllegal()
    {
        Assert.Throws<BusinessRuleViolationException>(() => Create(CampaignStatus.Active).Plan(Now));
    }

    [Fact]
    public void Plan_RaisesEvent_WithSuppliedTimestamp()
    {
        var later = Now.AddHours(1);
        var campaign = Create();
        campaign.Plan(later);

        var evt = Assert.Single(campaign.DomainEvents.OfType<CampaignPlannedDomainEvent>());
        Assert.Equal(campaign.Id, evt.CampaignId);
        Assert.Equal(later, evt.OccurredOnUtc);
    }

    [Fact]
    public void Activate_RaisesEvent()
    {
        var campaign = Create();
        campaign.Activate(Now);
        var evt = Assert.Single(campaign.DomainEvents.OfType<CampaignActivatedDomainEvent>());
        Assert.Equal(campaign.Id, evt.CampaignId);
        Assert.Equal(Now, evt.OccurredOnUtc);
    }

    [Fact]
    public void Complete_RaisesEvent()
    {
        var campaign = Create(CampaignStatus.Active);
        campaign.Complete(Now);
        Assert.Single(campaign.DomainEvents.OfType<CampaignCompletedDomainEvent>());
    }

    [Fact]
    public void Reopen_RaisesEvent()
    {
        var campaign = Create(CampaignStatus.Active);
        campaign.Complete(Now);
        campaign.Reopen(Now);
        Assert.Single(campaign.DomainEvents.OfType<CampaignReopenedDomainEvent>());
    }

    [Fact]
    public void Archive_RaisesEvent()
    {
        var campaign = Create();
        campaign.Archive(Now);
        Assert.Single(campaign.DomainEvents.OfType<CampaignArchivedDomainEvent>());
    }

    [Fact]
    public void Restore_RaisesEvent()
    {
        var campaign = Create();
        campaign.Archive(Now);
        campaign.Restore(Now);
        Assert.Single(campaign.DomainEvents.OfType<CampaignRestoredDomainEvent>());
    }

    [Fact]
    public void IllegalTransition_RaisesNoEvent()
    {
        var campaign = Create(CampaignStatus.Active); // already Active
        Assert.Throws<BusinessRuleViolationException>(() => campaign.Plan(Now));
        Assert.DoesNotContain(campaign.DomainEvents, e => e is CampaignPlannedDomainEvent);
    }

    [Fact]
    public void SetDescription_BlankClears()
    {
        var campaign = Create();
        campaign.SetDescription("  seasonal  ");
        Assert.Equal("seasonal", campaign.Description);

        campaign.SetDescription("   ");
        Assert.Null(campaign.Description);
    }
}
