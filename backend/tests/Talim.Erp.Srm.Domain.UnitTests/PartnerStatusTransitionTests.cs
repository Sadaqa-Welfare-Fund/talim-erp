using Talim.Erp.SharedKernel.Exceptions;
using Talim.Erp.Srm.Domain.Partners;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Domain.Partners.Events;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Domain.UnitTests;

// The status state machine lives in the aggregate: Draft is the birth state and
// only the guarded transitions move it. These cover the legal moves, reject the
// illegal ones, and assert each legal move raises its lifecycle domain event with
// the supplied timestamp (the domain reads no clock).
public class PartnerStatusTransitionTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = Now.AddHours(1);

    private static PartnerAggregate NewDraft() =>
        PartnerTestData.ValidPartner("Acme Relief", Now);

    private static PartnerAggregate NewActive()
    {
        var p = NewDraft();
        p.Activate(Now);
        return p;
    }

    [Fact]
    public void Activate_FromDraft_SetsActive()
    {
        var p = NewDraft();
        p.Activate(Now);
        Assert.Equal(PartnerStatus.Active, p.Status);
    }

    [Fact]
    public void Activate_FromSuspended_SetsActive()
    {
        var p = NewActive();
        p.Suspend(Now);
        p.Activate(Now);
        Assert.Equal(PartnerStatus.Active, p.Status);
    }

    [Fact]
    public void Suspend_FromActive_SetsSuspended()
    {
        var p = NewActive();
        p.Suspend(Now);
        Assert.Equal(PartnerStatus.Suspended, p.Status);
    }

    [Fact]
    public void Archive_FromDraft_SetsArchived()
    {
        var p = NewDraft();
        p.Archive(Now);
        Assert.Equal(PartnerStatus.Archived, p.Status);
    }

    [Fact]
    public void Archive_FromActive_SetsArchived()
    {
        var p = NewActive();
        p.Archive(Now);
        Assert.Equal(PartnerStatus.Archived, p.Status);
    }

    [Fact]
    public void Restore_FromArchived_SetsActive()
    {
        var p = NewDraft();
        p.Archive(Now);
        p.Restore(Now);
        Assert.Equal(PartnerStatus.Active, p.Status);
    }

    [Fact]
    public void Activate_FromActive_Throws()
    {
        var p = NewActive();
        Assert.Throws<BusinessRuleViolationException>(() => p.Activate(Now));
    }

    [Fact]
    public void Suspend_FromDraft_Throws()
    {
        var p = NewDraft();
        Assert.Throws<BusinessRuleViolationException>(() => p.Suspend(Now));
    }

    [Fact]
    public void Restore_FromDraft_Throws()
    {
        var p = NewDraft();
        Assert.Throws<BusinessRuleViolationException>(() => p.Restore(Now));
    }

    [Fact]
    public void Archive_WhenAlreadyArchived_Throws()
    {
        var p = NewDraft();
        p.Archive(Now);
        Assert.Throws<BusinessRuleViolationException>(() => p.Archive(Now));
    }

    [Fact]
    public void Activate_RaisesEvent_WithSuppliedTimestamp()
    {
        var p = NewDraft();
        p.Activate(Later);

        var evt = Assert.Single(p.DomainEvents.OfType<PartnerActivatedDomainEvent>());
        Assert.Equal(p.Id, evt.PartnerId);
        Assert.Equal(Later, evt.OccurredOnUtc);
    }

    [Fact]
    public void Suspend_RaisesEvent_WithSuppliedTimestamp()
    {
        var p = NewActive();
        p.Suspend(Later);

        var evt = Assert.Single(p.DomainEvents.OfType<PartnerSuspendedDomainEvent>());
        Assert.Equal(p.Id, evt.PartnerId);
        Assert.Equal(Later, evt.OccurredOnUtc);
    }

    [Fact]
    public void Archive_RaisesEvent_WithSuppliedTimestamp()
    {
        var p = NewActive();
        p.Archive(Later);

        var evt = Assert.Single(p.DomainEvents.OfType<PartnerArchivedDomainEvent>());
        Assert.Equal(p.Id, evt.PartnerId);
        Assert.Equal(Later, evt.OccurredOnUtc);
    }

    [Fact]
    public void Restore_RaisesEvent_WithSuppliedTimestamp()
    {
        var p = NewDraft();
        p.Archive(Now);
        p.Restore(Later);

        var evt = Assert.Single(p.DomainEvents.OfType<PartnerRestoredDomainEvent>());
        Assert.Equal(p.Id, evt.PartnerId);
        Assert.Equal(Later, evt.OccurredOnUtc);
    }

    [Fact]
    public void IllegalTransition_RaisesNoLifecycleEvent()
    {
        var p = NewActive(); // one legal Activate event from here
        Assert.Throws<BusinessRuleViolationException>(() => p.Activate(Now));

        // The rejected Activate added nothing: still exactly one activate event, from NewActive().
        Assert.Single(p.DomainEvents.OfType<PartnerActivatedDomainEvent>());
    }
}
