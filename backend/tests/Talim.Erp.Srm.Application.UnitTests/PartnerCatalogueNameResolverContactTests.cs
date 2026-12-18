using Moq;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags.Aggregates;
using Talim.Erp.Srm.Domain.Contacts.Enums;
using Talim.Erp.Srm.Domain.Partners.ValueObjects;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Application.UnitTests;

// The resolver no longer decides what a partner's PRIMARY CONTACT is — it projects what the caller hands it.
// That is the fix: looking the primary contact up here would run before the handler's staged write is flushed
// and would describe the command as not having happened.
//
// It does hold an IContactRepository again, for a different question: a partner's LANGUAGES are derived from
// its active contacts, and that query has to live somewhere every full-partner read passes through. The
// staleness hazard the note above describes is real and now reachable again, so it is bounded deliberately —
// see the warning on PartnerCatalogueNameResolver. No command that returns a partner stages a write to a
// contact's languages or its partner link, which is what keeps the derived set current; a future one that did
// would reopen exactly this defect.
//
// What is worth asserting, then, is that the contact given is the contact projected, and that its country joins
// the lookup the partner already performs. The projection tests elsewhere cannot see that union — they are handed
// a names bag that already contains the country, so they stay green even if the resolver never asks for it.
public sealed class PartnerCatalogueNameResolverContactTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Australia = Guid.NewGuid();
    private static readonly Guid Sydney = Guid.NewGuid();
    private static readonly Guid Kenya = Guid.NewGuid();
    private static readonly Guid Nairobi = Guid.NewGuid();
    private static readonly Guid Ngo = Guid.NewGuid();

    private static PartnerAggregate BuildPartner() => PartnerAggregate.Create(
        "Acme Relief", Now, Ngo,
        EmailAddress.Create("hi@acme.org"),
        PhoneNumber.Create("+61400000000"),
        Address.Create("1 King St", null, Sydney, null, "2000", Australia));

    private static ContactAggregate BuildContact()
    {
        var contact = ContactAggregate.Create(
            "Amina Yusuf", Now,
            EmailAddress.Create("amina@acme.org"),
            PhoneNumber.Create("+254700000000"));
        contact.SetLocation(Kenya, Nairobi);
        contact.SetContactType(ContactType.Primary);
        return contact;
    }

    /// <summary>The country ids the resolver asked for, captured so the union can be asserted directly.</summary>
    private List<Guid> _requestedCountryIds = [];

    private PartnerCatalogueNameResolver Resolver()
    {
        var countries = new Mock<ICountryRepository>();
        var cities = new Mock<ICityRepository>();
        var languages = new Mock<ILanguageRepository>();
        var programAreas = new Mock<IProgramAreaRepository>();
        var redFlags = new Mock<IRedFlagRepository>();
        var partnerTypes = new Mock<IPartnerTypeRepository>();

        countries
            .Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .Callback<IEnumerable<Guid>, CancellationToken>((ids, _) => _requestedCountryIds = ids.ToList())
            .ReturnsAsync([]);
        cities.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        languages.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        programAreas.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        redFlags.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        partnerTypes.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        // The contact repository answers only the derived-languages question. These fixtures give it nothing
        // to find, which is the right answer for a partner whose contacts are not the subject of the test.
        var contacts = new Mock<IContactRepository>();
        contacts.Setup(r => r.ListSpokenLanguageIdsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        return new PartnerCatalogueNameResolver(
            countries.Object, cities.Object, languages.Object, contacts.Object, programAreas.Object,
            redFlags.Object, partnerTypes.Object, NoUsers(), new Mock<ITagRepository>().Object);
    }

    /// <summary>A seam that names nobody. These fixtures record no approval and no signed MoU, so the resolver
    /// should never call it — and if it does, an empty map is the same answer the real one would give.</summary>
    private static IUserDisplayNameDirectory NoUsers()
    {
        var users = new Mock<IUserDisplayNameDirectory>();
        users.Setup(u => u.GetDisplayNamesAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, string>());
        return users.Object;
    }

    [Fact]
    public async Task ThePassedContact_IsTheContactProjected()
    {
        var contact = BuildContact();

        var names = await Resolver().ResolveAsync(BuildPartner(), contact, CancellationToken.None);

        Assert.Same(contact, names.PrimaryContact);
    }

    // Null is a legitimate answer the caller supplies — a partner with no primary, or the clear branch of the
    // primary-contact handler saying what it just staged.
    [Fact]
    public async Task NoContactPassed_ResolvesToNull()
    {
        var names = await Resolver().ResolveAsync(BuildPartner(), primaryContact: null, CancellationToken.None);

        Assert.Null(names.PrimaryContact);
    }

    // The contact's country name is free only because its id joins the lookup the partner already performs —
    // which is why the contact arrives as a parameter rather than being layered on after that lookup has run.
    [Fact]
    public async Task TheContactsCountryJoinsThePartnersCountryLookup()
    {
        await Resolver().ResolveAsync(BuildPartner(), BuildContact(), CancellationToken.None);

        Assert.Contains(Kenya, _requestedCountryIds);      // the contact's
        Assert.Contains(Australia, _requestedCountryIds);  // the partner's address, unioned as before
    }

    [Fact]
    public async Task WithoutAPrimaryContact_OnlyThePartnersOwnCountriesAreRequested()
    {
        await Resolver().ResolveAsync(BuildPartner(), primaryContact: null, CancellationToken.None);

        Assert.DoesNotContain(Kenya, _requestedCountryIds);
        Assert.Contains(Australia, _requestedCountryIds);
    }
}
