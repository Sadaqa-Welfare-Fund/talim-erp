using Ardalis.Result;
using Moq;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Partners.Commands.SetPartnerPrimaryContact;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Domain.Contacts.Enums;
using Talim.Erp.Srm.Domain.Contacts.Events;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Application.UnitTests;

public class SetPartnerPrimaryContactHandlerTests
{
    private static readonly DateTimeOffset Now = PartnerTestData.DefaultNow;
    private readonly Mock<IPartnerRepository> _partners = new();
    private readonly Mock<IContactRepository> _contacts = new();
    private readonly Mock<IPartnerCatalogueNameResolver> _names = PartnerTestData.NameResolver();

    private static ContactAggregate Contact(Guid? partnerId = null)
    {
        var contact = ContactAggregate.Create(
            "Amina", Now, EmailAddress.Create("amina@acme.org"),
            PhoneNumber.Create("+254700000000"));
        contact.SetContactType(ContactType.Primary);
        if (partnerId is not null)
        {
            contact.LinkToPartner(partnerId, DateTimeOffset.UtcNow);
        }
        return contact;
    }

    private SetPartnerPrimaryContactCommandHandler Handler() =>
        new(_partners.Object, _contacts.Object, TimeProvider.System, _names.Object);

    private PartnerAggregate LoadPartner()
    {
        var partner = PartnerTestData.ValidPartner("Acme", Now);
        _partners.Setup(r => r.GetWithReferencesAsync(partner.Id, It.IsAny<CancellationToken>())).ReturnsAsync(partner);
        return partner;
    }

    private void LoadContact(ContactAggregate contact) =>
        _contacts.Setup(r => r.GetByIdAsync(contact.Id, It.IsAny<CancellationToken>())).ReturnsAsync(contact);

    [Fact]
    public async Task PartnerMissing_ReturnsNotFound()
    {
        _partners.Setup(r => r.GetWithReferencesAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PartnerAggregate?)null);

        var result = await Handler().Handle(new SetPartnerPrimaryContactCommand(Guid.NewGuid(), Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    // The endpoint whose whole job is setting the primary contact must return it. This is the case that made
    // the contact object belong on every partner response rather than only on the read: answering with a null
    // contact immediately after setting one would be the least useful response of the eight.
    [Fact]
    public async Task SettingThePrimary_ReturnsTheContactItJustSet()
    {
        var partner = LoadPartner();
        var contact = Contact(partnerId: null);
        LoadContact(contact);

        var result = await Handler().Handle(
            new SetPartnerPrimaryContactCommand(partner.Id, contact.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value.PrimaryContact);
        Assert.Equal(contact.Id, result.Value.PrimaryContact!.Id);
        Assert.Equal(contact.Name, result.Value.PrimaryContact.Name);

        // The half of the fix a unit test can hold: the handler hands the resolver the contact it just marked,
        // rather than leaving the resolver to query for it (which read pre-command state). A mock cannot see the
        // staleness, but it can see the argument.
        _names.Verify(r => r.ResolveAsync(partner, contact, It.IsAny<CancellationToken>()), Times.Once);
    }

    // Switching returns the new contact, not the one it replaced — the case that returned the incumbent (the
    // tracked instance) before the fix, because the resolver's query read the database's pre-command state.
    [Fact]
    public async Task SwitchingThePrimary_ReturnsTheNewContact_NotTheReplaced()
    {
        var partner = LoadPartner();
        var incumbent = Contact(partner.Id);
        incumbent.MarkPrimaryFor(partner.Id, Now);
        var replacement = Contact(partner.Id);
        replacement.ClearDomainEvents();
        LoadContact(replacement);
        _contacts.Setup(r => r.GetPrimaryForPartnerAsync(partner.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(incumbent);

        var result = await Handler().Handle(
            new SetPartnerPrimaryContactCommand(partner.Id, replacement.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(replacement.Id, result.Value.PrimaryContact!.Id);
        _names.Verify(r => r.ResolveAsync(partner, replacement, It.IsAny<CancellationToken>()), Times.Once);
        _names.Verify(r => r.ResolveAsync(partner, incumbent, It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ClearingThePrimary_ReturnsNoContact()
    {
        var partner = LoadPartner();
        var incumbent = Contact(partner.Id);
        incumbent.MarkPrimaryFor(partner.Id, Now);
        _contacts.Setup(r => r.GetPrimaryForPartnerAsync(partner.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(incumbent);

        var result = await Handler().Handle(
            new SetPartnerPrimaryContactCommand(partner.Id, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.PrimaryContact);
        // Clearing hands the resolver null — not the contact it just unmarked, which is what a query would have
        // read back from the not-yet-flushed database.
        _names.Verify(r => r.ResolveAsync(partner, null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UnlinkedContact_IsAdoptedAndMadePrimary()
    {
        var partner = LoadPartner();
        var contact = Contact(partnerId: null);
        LoadContact(contact);

        var result = await Handler().Handle(new SetPartnerPrimaryContactCommand(partner.Id, contact.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(partner.Id, contact.PrimaryForPartnerId);
        Assert.Equal(partner.Id, contact.PartnerId); // adopted
        _contacts.Verify(r => r.UpdateAsync(contact, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ContactAlreadyOnThisPartner_IsMadePrimary_NoAdopt()
    {
        var partner = LoadPartner();
        var contact = Contact(partnerId: partner.Id);
        contact.ClearDomainEvents();   // the builder links on construction; only the handler's events matter here
        LoadContact(contact);

        var result = await Handler().Handle(new SetPartnerPrimaryContactCommand(partner.Id, contact.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(partner.Id, contact.PrimaryForPartnerId);
        // "No adopt" is about the link, not about whether anything was written. Under the pointer model marking
        // wrote the partner, so a contact write proved adoption; the marker lives on the contact now, so the
        // contact is always written and the link itself is what says no adoption happened.
        Assert.Equal(partner.Id, contact.PartnerId);
        Assert.Single(contact.DomainEvents.OfType<ContactPrimaryForPartnerChangedDomainEvent>());
        Assert.DoesNotContain(contact.DomainEvents, e => e is ContactPartnerLinkChangedDomainEvent);
    }

    [Fact]
    public async Task ForeignContact_IsRejected()
    {
        var partner = LoadPartner();
        var contact = Contact(partnerId: Guid.NewGuid()); // another partner
        LoadContact(contact);

        var result = await Handler().Handle(new SetPartnerPrimaryContactCommand(partner.Id, contact.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Null(contact.PrimaryForPartnerId);
    }

    [Fact]
    public async Task MissingContact_IsRejected()
    {
        var partner = LoadPartner();
        _contacts.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ContactAggregate?)null);

        var result = await Handler().Handle(new SetPartnerPrimaryContactCommand(partner.Id, Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
    }

    [Fact]
    public async Task NullContact_ClearsPrimary_NoContactLoaded()
    {
        var partner = LoadPartner();
        var incumbent = Contact(partner.Id);
        incumbent.MarkPrimaryFor(partner.Id, Now);
        _contacts.Setup(r => r.GetPrimaryForPartnerAsync(partner.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(incumbent);

        var result = await Handler().Handle(new SetPartnerPrimaryContactCommand(partner.Id, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Null(incumbent.PrimaryForPartnerId);
        _contacts.Verify(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // 3.2a: naming the contact that already holds the marker must change nothing and log nothing. Asserting the
    // returned state is not enough — a clear-then-mark implementation returns the right state while raising two
    // events and appending two rows.
    [Fact]
    public async Task NamingTheCurrentPrimary_ChangesNothingAndRaisesNothing()
    {
        var partner = LoadPartner();
        var incumbent = Contact(partner.Id);
        incumbent.MarkPrimaryFor(partner.Id, Now);
        incumbent.ClearDomainEvents();
        _contacts.Setup(r => r.GetPrimaryForPartnerAsync(partner.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(incumbent);

        var result = await Handler().Handle(
            new SetPartnerPrimaryContactCommand(partner.Id, incumbent.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(partner.Id, incumbent.PrimaryForPartnerId);
        Assert.Empty(incumbent.DomainEvents);
        _contacts.Verify(r => r.UpdateAsync(It.IsAny<ContactAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
        // The no-op still returns the primary: it hands the resolver the incumbent, unchanged.
        _names.Verify(r => r.ResolveAsync(partner, incumbent, It.IsAny<CancellationToken>()), Times.Once);
    }
}
