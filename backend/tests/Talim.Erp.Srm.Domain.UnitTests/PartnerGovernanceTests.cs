using Talim.Erp.Srm.Domain.Partners;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Domain.Partners.Events;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Domain.UnitTests;

public class PartnerGovernanceTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static PartnerAggregate NewPartner()
    {
        var partner = PartnerTestData.ValidPartner("Acme", Now);
        partner.ClearDomainEvents();
        return partner;
    }

    [Fact]
    public void Approve_SetsGateAndAudit_AndRaisesEvent()
    {
        var partner = NewPartner();
        var user = Guid.NewGuid();

        partner.ApproveForNewProjects(Now, user, "  Board approved  ");

        Assert.True(partner.ApprovedForNewProjects);
        Assert.Equal(Now, partner.ApprovedOnUtc);
        Assert.Equal(user, partner.ApprovedByUserId);
        Assert.Equal("Board approved", partner.ApprovalReason);
        Assert.IsType<PartnerApprovedForNewProjectsDomainEvent>(Assert.Single(partner.DomainEvents));
    }

    [Fact]
    public void Approve_NullActor_IsTolerated()
    {
        var partner = NewPartner();

        partner.ApproveForNewProjects(Now, null, null);

        Assert.True(partner.ApprovedForNewProjects);
        Assert.Null(partner.ApprovedByUserId);
        Assert.Null(partner.ApprovalReason);
    }

    [Fact]
    public void Revoke_ClearsGate_AndRaisesEvent()
    {
        var partner = NewPartner();
        partner.ApproveForNewProjects(Now, Guid.NewGuid(), "ok");
        partner.ClearDomainEvents();

        partner.RevokeApprovalForNewProjects(Now, null, "MoU lapsed");

        Assert.False(partner.ApprovedForNewProjects);
        Assert.Equal("MoU lapsed", partner.ApprovalReason);
        Assert.IsType<PartnerApprovalRevokedDomainEvent>(Assert.Single(partner.DomainEvents));
    }

    [Fact]
    public void SignMou_RecordsAudit_AndRaisesEvent()
    {
        var partner = NewPartner();
        var user = Guid.NewGuid();

        partner.SignMou(Now, user);

        Assert.True(partner.MouSigned);
        Assert.Equal(Now, partner.MouSignedOnUtc);
        Assert.Equal(user, partner.MouSignedByUserId);
        Assert.IsType<PartnerMouSignedDomainEvent>(Assert.Single(partner.DomainEvents));
    }

    [Fact]
    public void SetDueDiligenceStatus_Changes_AndRaisesEvent()
    {
        var partner = NewPartner();

        partner.SetDueDiligenceStatus(DueDiligenceStatus.Approved, Now, null);

        Assert.Equal(DueDiligenceStatus.Approved, partner.DueDiligenceStatus);
        var evt = Assert.IsType<PartnerDueDiligenceChangedDomainEvent>(Assert.Single(partner.DomainEvents));
        Assert.Equal("Approved", evt.Status);
    }

    [Fact]
    public void SetDueDiligenceStatus_OnAChange_RecordsWhenAndWho()
    {
        var partner = NewPartner();
        var user = Guid.NewGuid();

        partner.SetDueDiligenceStatus(DueDiligenceStatus.Approved, Now, user);

        Assert.Equal(Now, partner.DueDiligenceChangedOnUtc);
        Assert.Equal(user, partner.DueDiligenceChangedByUserId);
    }

    [Fact]
    public void SetDueDiligenceStatus_ToTheSameValue_KeepsTheEarlierStamp()
    {
        var partner = NewPartner();
        var first = Guid.NewGuid();
        partner.SetDueDiligenceStatus(DueDiligenceStatus.InProgress, Now, first);

        partner.SetDueDiligenceStatus(DueDiligenceStatus.InProgress, Now.AddDays(1), Guid.NewGuid());

        Assert.Equal(Now, partner.DueDiligenceChangedOnUtc);
        Assert.Equal(first, partner.DueDiligenceChangedByUserId);
    }

    [Fact]
    public void NewPartner_HasNoDueDiligenceStamp()
    {
        var partner = NewPartner();

        Assert.Null(partner.DueDiligenceChangedOnUtc);
        Assert.Null(partner.DueDiligenceChangedByUserId);
    }

    // The compliance surface is full-replace, so it re-sends the status on every save. The event announces a
    // change; firing it for a save that moved nothing would make its name a lie.

    [Fact]
    public void SetDueDiligenceStatus_ToTheSameValue_RaisesNothing()
    {
        var partner = NewPartner();
        partner.SetDueDiligenceStatus(DueDiligenceStatus.InProgress, Now, null);
        partner.ClearDomainEvents();

        partner.SetDueDiligenceStatus(DueDiligenceStatus.InProgress, Now, null);

        Assert.Equal(DueDiligenceStatus.InProgress, partner.DueDiligenceStatus);
        Assert.Empty(partner.DomainEvents);
    }

    [Fact]
    public void SetDueDiligenceStatus_ToTheDefaultItWasBornWith_RaisesNothing()
    {
        var partner = NewPartner();

        partner.SetDueDiligenceStatus(DueDiligenceStatus.NotStarted, Now, null);

        Assert.Empty(partner.DomainEvents);
    }

    // A partner always carries a risk level, and it is derived: nobody can set one. The bands, the transition
    // event and the return to Unassessed all live in PartnerRiskDerivationTests; this file keeps only the
    // governance-facing fact that a partner is born without a judgement.

    [Fact]
    public void NewPartner_IsBornUnassessed()
    {
        var partner = NewPartner();

        // Not Low. Nobody has rated this partner, and Low would be a judgement in its favour that no one made.
        Assert.Equal(RiskLevel.Unassessed, partner.RiskLevel);
    }
}
