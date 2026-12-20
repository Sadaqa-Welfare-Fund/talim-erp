using Ardalis.Result;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Contacts.Commands.CreateContact;
using Talim.Erp.Srm.Application.Features.Contacts.Mappers;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;

namespace Talim.Erp.Srm.Application.UnitTests;

// The batch shape's own handler test: no test exercised this slice before the batch cap lifted, because a
// frozen one-entry batch behaved exactly like the single-create handler it replaced. These cover what only a
// batch of more than one can show — ordering, all-or-nothing, indexed refusals and the collapse of the
// reference checks from one query per contact to one per catalogue.
public class CreateContactCommandHandlerTests
{
    private readonly Mock<IContactRepository> _repository = new();
    private readonly Mock<ICountryRepository> _countries = new();
    private readonly Mock<ICityRepository> _cities = new();
    private readonly Mock<ILanguageRepository> _languages = new();
    private readonly Mock<IPartnerRepository> _partners = new();
    private readonly Mock<IContactCatalogueNameResolver> _names = new();

    private static CreateContactItem Item(string name, Guid? countryId = null) => new(
        name,
        Email: $"{name.ToLowerInvariant()}@acme.org",
        Phone: "+254700000000",
        CountryId: countryId ?? Guid.NewGuid());

    private void SetupAll()
    {
        _countries.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _cities.Setup(r => r.ExistsInCountryAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _languages.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _partners.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _names
            .Setup(r => r.ResolveForListAsync(It.IsAny<IEnumerable<ContactAggregate>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ContactCatalogueNames.Empty);
        SetupAdd();
    }

    private void SetupAdd() =>
        _repository
            .Setup(r => r.AddAsync(It.IsAny<ContactAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ContactAggregate c, CancellationToken _) => c);

    private CreateContactCommandHandler Handler() =>
        new(_repository.Object, _countries.Object, _cities.Object, _languages.Object, _partners.Object,
            TimeProvider.System, _names.Object, new Mock<ITagRepository>().Object);

    [Fact]
    public async Task Several_contacts_are_created_in_submitted_order()
    {
        SetupAll();
        var result = await Handler().Handle(
            new CreateContactCommand([Item("Amina"), Item("Bilal"), Item("Chen")]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(["Amina", "Bilal", "Chen"], result.Value.Select(c => c.Name));
    }

    [Fact]
    public async Task One_bad_reference_creates_nothing()
    {
        // The assertion that matters most in this whole plan. A handler that saved per iteration would leave
        // the first two contacts behind and fail on the third; the repository must see no Add at all.
        SetupAll();
        _countries.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await Handler().Handle(
            new CreateContactCommand([Item("Amina"), Item("Bilal", countryId: Guid.NewGuid())]),
            CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        _repository.Verify(
            r => r.AddAsync(It.IsAny<ContactAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task An_unknown_reference_is_reported_against_the_entry_that_used_it()
    {
        SetupAll();
        _countries.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await Handler().Handle(
            new CreateContactCommand([Item("Amina"), Item("Bilal", countryId: Guid.NewGuid())]),
            CancellationToken.None);

        // Not "Contacts" and not "CountryId" — the position is what lets a five-row form mark the right row.
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "Contacts[1].CountryId");
    }

    [Fact]
    public async Task Two_entries_naming_the_same_unknown_country_are_both_reported()
    {
        // The central exposure of this collapse: a handler that reported only the first referencing entry, or
        // that collapsed to one error per failing id instead of one per entry that used it, would still pass
        // every other test in this file. Asserting the count catches a spurious third error too.
        SetupAll();
        _countries.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        var unknownCountry = Guid.NewGuid();

        var result = await Handler().Handle(
            new CreateContactCommand([
                Item("Amina", countryId: unknownCountry),
                Item("Bilal", countryId: unknownCountry),
            ]),
            CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Equal(2, result.ValidationErrors.Count());
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "Contacts[0].CountryId");
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "Contacts[1].CountryId");
    }

    [Fact]
    public async Task An_entry_with_an_unknown_country_is_not_also_checked_for_its_city()
    {
        // Without the skip, this entry would also ask ExistsInCountryAsync against a country already known
        // bad — a wasted query — and could report a second, misleading CityId error against a city that may
        // be perfectly fine. The old singular handler had this short-circuit for free, being sequential.
        SetupAll();
        _countries.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await Handler().Handle(
            new CreateContactCommand([Item("Amina") with { CityId = Guid.NewGuid() }]), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.DoesNotContain(result.ValidationErrors, e => e.Identifier == "Contacts[0].CityId");
        _cities.Verify(
            r => r.ExistsInCountryAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Two_entries_sharing_a_country_ask_the_catalogue_once()
    {
        // Pins the N+1 collapse. Without this, a later refactor can restore the per-contact lookup and no test
        // notices — the behaviour is identical, only the query count changes.
        SetupAll();
        var country = Guid.NewGuid();

        await Handler().Handle(
            new CreateContactCommand([Item("Amina", countryId: country), Item("Bilal", countryId: country)]),
            CancellationToken.None);

        _countries.Verify(
            r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
