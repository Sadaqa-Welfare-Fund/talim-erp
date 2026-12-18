using Moq;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Contacts.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Aggregates;
using Talim.Erp.Srm.Domain.Contacts.Enums;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Application.UnitTests;

// A contact named its partner by bare id — the one reference in the payload a client could not display without
// a second call, on the detail and on every row of the list. These pin the projection and, more importantly,
// the cost: the list must resolve a page's partners in one lookup, and an unlinked contact must issue none.
public sealed class ContactPartnerReferenceTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Kenya = Guid.NewGuid();
    private static readonly Guid Nairobi = Guid.NewGuid();

    private readonly Mock<IPartnerRepository> _partners = new();

    private static ContactAggregate BuildContact(Guid? partnerId = null)
    {
        var contact = ContactAggregate.Create(
            "Amina Yusuf", Now,
            EmailAddress.Create("amina@acme.org"),
            PhoneNumber.Create("+254700000000"));
        contact.SetLocation(Kenya, Nairobi);
        contact.SetContactType(ContactType.Primary);
        if (partnerId is not null)
        {
            contact.LinkToPartner(partnerId, Now);
        }

        return contact;
    }

    private static ContactCatalogueNames NamesWith(Guid partnerId, string partnerName) =>
        ContactCatalogueNames.From([(Kenya, "Kenya"), (partnerId, partnerName)]);

    // ── Projection ───────────────────────────────────────────────────────────

    [Fact]
    public void ALinkedContact_ProjectsThePartnersIdAndName()
    {
        var partnerId = Guid.NewGuid();
        var contact = BuildContact(partnerId);

        var dto = ContactMappers.ToDto(contact, NamesWith(partnerId, "Acme Relief"));

        Assert.NotNull(dto.Partner);
        Assert.Equal(partnerId, dto.Partner!.Id);
        Assert.Equal("Acme Relief", dto.Partner.Name);
    }

    [Fact]
    public void AnUnlinkedContact_ProjectsNull()
    {
        var dto = ContactMappers.ToDto(BuildContact(), ContactCatalogueNames.From([(Kenya, "Kenya")]));

        Assert.Null(dto.Partner);
    }

    [Fact]
    public void AListItem_CarriesThePartnerToo()
    {
        var partnerId = Guid.NewGuid();
        var contact = BuildContact(partnerId);

        var item = ContactMappers.ToListItemDto(contact, NamesWith(partnerId, "Acme Relief"));

        Assert.Equal(partnerId, item.Partner!.Id);
        Assert.Equal("Acme Relief", item.Partner.Name);
    }

    [Fact]
    public void AnUnlinkedListItem_CarriesNull()
    {
        var item = ContactMappers.ToListItemDto(BuildContact(), ContactCatalogueNames.From([(Kenya, "Kenya")]));

        Assert.Null(item.Partner);
    }

    // The id lives on the object and nowhere else — it is what a contact write sends back as partnerId.
    [Fact]
    public void TheResponseCarriesTheReferenceOnce()
    {
        var partnerId = Guid.NewGuid();
        var response = ContactMappers.ToResponse(
            ContactMappers.ToDto(BuildContact(partnerId), NamesWith(partnerId, "Acme Relief")));

        Assert.Equal(partnerId, response.Partner!.Id);
        Assert.Equal("Acme Relief", response.Partner.Name);
    }

    // ── Cost ─────────────────────────────────────────────────────────────────

    private ContactCatalogueNameResolver Resolver(List<Guid>? capturedPartnerIds = null)
    {
        var countries = new Mock<ICountryRepository>();
        var cities = new Mock<ICityRepository>();
        var languages = new Mock<ILanguageRepository>();

        countries.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        cities.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        languages.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _partners.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .Callback<IEnumerable<Guid>, CancellationToken>((ids, _) => capturedPartnerIds?.AddRange(ids))
            .ReturnsAsync([]);

        return new ContactCatalogueNameResolver(countries.Object, cities.Object, languages.Object, _partners.Object, new Mock<ITagRepository>().Object);
    }

    [Fact]
    public async Task AnUnlinkedContact_IssuesNoPartnerLookup()
    {
        await Resolver().ResolveAsync(BuildContact(), CancellationToken.None);

        _partners.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ALinkedContact_IssuesOneLookup()
    {
        var partnerId = Guid.NewGuid();
        var captured = new List<Guid>();

        await Resolver(captured).ResolveAsync(BuildContact(partnerId), CancellationToken.None);

        _partners.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal([partnerId], captured);
    }

    // The property that makes naming the partner affordable in a list at all. A per-row regression would still
    // produce a correct payload and pass every projection test above — only the call count catches it.
    [Fact]
    public async Task APageSpanningSeveralPartners_ResolvesThemInOneLookup()
    {
        var acme = Guid.NewGuid();
        var globe = Guid.NewGuid();
        var captured = new List<Guid>();
        var page = new[]
        {
            BuildContact(acme), BuildContact(globe), BuildContact(acme), BuildContact(),
        };

        await Resolver(captured).ResolveForListAsync(page, CancellationToken.None);

        _partners.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Once);
        Assert.Contains(acme, captured);
        Assert.Contains(globe, captured);
    }

    [Fact]
    public async Task APageWithNoLinkedContacts_IssuesNoPartnerLookup()
    {
        await Resolver().ResolveForListAsync([BuildContact(), BuildContact()], CancellationToken.None);

        _partners.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
