using Moq;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Contacts.Events;
using Talim.Erp.Srm.Application.Features.Partners.Commands.SetPartnerPrimaryContact;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Domain.Contacts.Aggregates;
using Talim.Erp.Srm.Domain.Contacts.Enums;
using Talim.Erp.Srm.Domain.Contacts.Events;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The primary-contact decision writes one row on the partner's log and one per marker move on the contacts'.
/// Moving the marker from A to B takes two aggregates and two events, and the partner's log must still show one
/// `PrimaryContactChanged` row naming B — otherwise the timeline reads "cleared" and "set to B" with an identical
/// `OccurredOnUtc`, and no ordering recovers which is current.
/// <para>
/// The command handler and the event handler are both real here; only the repositories are mocked. Domain events
/// are drained by hand because the dispatch interceptor belongs to the DbContext, which a unit test has none of.
/// </para>
/// </summary>
public class PrimaryContactActivityLogTests
{
    private static readonly DateTimeOffset Occurred = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = PartnerTestData.DefaultNow;

    private readonly Mock<IPartnerActivityLogRepository> _partnerLog = new();
    private readonly Mock<IContactActivityLogRepository> _contactLog = new();
    private readonly List<PartnerActivityLog> _partnerRows = [];
    private readonly List<ContactActivityLog> _contactRows = [];

    public PrimaryContactActivityLogTests()
    {
        _partnerLog
            .Setup(r => r.AddAsync(It.IsAny<PartnerActivityLog>(), It.IsAny<CancellationToken>()))
            .Callback<PartnerActivityLog, CancellationToken>((log, _) => _partnerRows.Add(log))
            .ReturnsAsync((PartnerActivityLog log, CancellationToken _) => log);

        _contactLog
            .Setup(r => r.AddAsync(It.IsAny<ContactActivityLog>(), It.IsAny<CancellationToken>()))
            .Callback<ContactActivityLog, CancellationToken>((log, _) => _contactRows.Add(log))
            .ReturnsAsync((ContactActivityLog log, CancellationToken _) => log);
    }

    private Task HandleAsync(ContactPrimaryForPartnerChangedDomainEvent e) =>
        new ContactPrimaryForPartnerChangedDomainEventHandler(_partnerLog.Object, _contactLog.Object)
            .Handle(e, CancellationToken.None)
            .AsTask();

    /// <summary>Stands in for the dispatch interceptor: every marker event the contacts registered, in the order
    /// the handler raised them.</summary>
    private async Task DispatchMarkerEventsAsync(params ContactAggregate[] contacts)
    {
        foreach (var e in contacts.SelectMany(c => c.DomainEvents).OfType<ContactPrimaryForPartnerChangedDomainEvent>())
        {
            await HandleAsync(e);
        }
    }

    // ── The event handler in isolation ───────────────────────────────────────

    [Fact]
    public async Task Set_WritesThePartnerRowAndTheContactRow()
    {
        var (partnerId, contactId) = (Guid.NewGuid(), Guid.NewGuid());

        await HandleAsync(new ContactPrimaryForPartnerChangedDomainEvent(contactId, partnerId, contactId, Occurred));

        var partnerRow = Assert.Single(_partnerRows);
        Assert.Equal(partnerId, partnerRow.PartnerId);
        Assert.Equal("PrimaryContactChanged", partnerRow.Action);
        Assert.Contains(contactId.ToString(), partnerRow.Description);
        Assert.Equal(Occurred, partnerRow.OccurredOnUtc);

        var contactRow = Assert.Single(_contactRows);
        Assert.Equal("MarkedPrimary", contactRow.Action);
    }

    // A clear with no successor is a decision of its own — the request that names no contact, or a contact
    // leaving its partner. The partner's log has to show it, or "we have no main contact" never gets recorded.
    [Fact]
    public async Task StandaloneClear_WritesThePartnerRow()
    {
        var (partnerId, contactId) = (Guid.NewGuid(), Guid.NewGuid());

        await HandleAsync(new ContactPrimaryForPartnerChangedDomainEvent(contactId, partnerId, null, Occurred));

        var partnerRow = Assert.Single(_partnerRows);
        Assert.Equal("PrimaryContactChanged", partnerRow.Action);
        Assert.Contains("cleared", partnerRow.Description, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("PrimaryMarkerCleared", Assert.Single(_contactRows).Action);
    }

    // The other half of a handover. The contact's row still lands — losing the marker is a fact about the
    // contact — but the partner's is left to the set that follows.
    [Fact]
    public async Task SupersededClear_WritesOnlyTheContactRow()
    {
        var (partnerId, contactId, successor) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        await HandleAsync(new ContactPrimaryForPartnerChangedDomainEvent(
            contactId, partnerId, null, Occurred, supersededByContactId: successor));

        Assert.Empty(_partnerRows);
        var contactRow = Assert.Single(_contactRows);
        Assert.Equal("PrimaryMarkerCleared", contactRow.Action);
        Assert.Contains(successor.ToString(), contactRow.Description);
    }

    // ── The switch, end to end ───────────────────────────────────────────────

    // The reviewed defect: A → B produced two PrimaryContactChanged rows, "cleared" then "set to B", both with
    // the command's single nowUtc. The spec allows exactly one row for the decision.
    [Fact]
    public async Task SwitchingFromAToB_AppendsOnePartnerRow_NamingB()
    {
        var partners = new Mock<IPartnerRepository>();
        var contacts = new Mock<IContactRepository>();
        var partner = PartnerTestData.ValidPartner("Acme", Now);
        partners.Setup(r => r.GetWithReferencesAsync(partner.Id, It.IsAny<CancellationToken>())).ReturnsAsync(partner);

        var a = Contact(partner.Id);
        a.MarkPrimaryFor(partner.Id, Now);
        a.ClearDomainEvents();
        var b = Contact(partner.Id);
        b.ClearDomainEvents();
        contacts.Setup(r => r.GetPrimaryForPartnerAsync(partner.Id, It.IsAny<CancellationToken>())).ReturnsAsync(a);
        contacts.Setup(r => r.GetByIdAsync(b.Id, It.IsAny<CancellationToken>())).ReturnsAsync(b);

        var result = await new SetPartnerPrimaryContactCommandHandler(
                partners.Object, contacts.Object, TimeProvider.System, PartnerTestData.NameResolver().Object)
            .Handle(new SetPartnerPrimaryContactCommand(partner.Id, b.Id), CancellationToken.None);
        Assert.True(result.IsSuccess);

        await DispatchMarkerEventsAsync(a, b);

        var partnerRow = Assert.Single(_partnerRows);
        Assert.Equal("PrimaryContactChanged", partnerRow.Action);
        Assert.Contains(b.Id.ToString(), partnerRow.Description);
        Assert.DoesNotContain(a.Id.ToString(), partnerRow.Description);

        // Both marker moves stay visible on the contacts' own logs — the decision is deduplicated, not the facts.
        Assert.Equal(2, _contactRows.Count);
        Assert.Equal("PrimaryMarkerCleared", Assert.Single(_contactRows, r => r.ContactId == a.Id).Action);
        Assert.Equal("MarkedPrimary", Assert.Single(_contactRows, r => r.ContactId == b.Id).Action);
    }

    // The clear-only request keeps its row after the fix — the guard is on the handover, not on clearing.
    [Fact]
    public async Task ClearingThePrimary_StillAppendsOnePartnerRow()
    {
        var partners = new Mock<IPartnerRepository>();
        var contacts = new Mock<IContactRepository>();
        var partner = PartnerTestData.ValidPartner("Acme", Now);
        partners.Setup(r => r.GetWithReferencesAsync(partner.Id, It.IsAny<CancellationToken>())).ReturnsAsync(partner);

        var a = Contact(partner.Id);
        a.MarkPrimaryFor(partner.Id, Now);
        a.ClearDomainEvents();
        contacts.Setup(r => r.GetPrimaryForPartnerAsync(partner.Id, It.IsAny<CancellationToken>())).ReturnsAsync(a);

        var result = await new SetPartnerPrimaryContactCommandHandler(
                partners.Object, contacts.Object, TimeProvider.System, PartnerTestData.NameResolver().Object)
            .Handle(new SetPartnerPrimaryContactCommand(partner.Id, null), CancellationToken.None);
        Assert.True(result.IsSuccess);

        await DispatchMarkerEventsAsync(a);

        Assert.Contains("cleared", Assert.Single(_partnerRows).Description, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("PrimaryMarkerCleared", Assert.Single(_contactRows).Action);
    }

    private static ContactAggregate Contact(Guid partnerId)
    {
        var contact = ContactAggregate.Create(
            "Amina", Now, EmailAddress.Create("amina@acme.org"),
            PhoneNumber.Create("+254700000000"));
        contact.SetContactType(ContactType.Primary);
        contact.LinkToPartner(partnerId, Now);
        return contact;
    }
}
