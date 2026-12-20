using Ardalis.Result;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Contacts.Commands.CreateContact;
using Talim.Erp.Srm.Application.Features.Contacts.Mappers;
using Talim.Erp.Srm.Application.Features.Partners.Commands.CreatePartner;
using Talim.Erp.Srm.Application.Features.Partners.Commands.UpdatePartner;
using Talim.Erp.Srm.Application.Features.Projects.Commands.CreateProject;
using Talim.Erp.Srm.Application.Features.Projects.Commands.UpdateProject;
using Talim.Erp.Srm.Application.Features.Projects.Mappers;
using Talim.Erp.Srm.Application.Features.Projects.Services;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Projects.ValueObjects;
using CampaignAggregate = Talim.Erp.Srm.Domain.Campaigns.Aggregates.Campaign;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;
using ProjectAggregate = Talim.Erp.Srm.Domain.Projects.Aggregates.Project;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The city-catalogue coherence rule at every consumer: a supplied city id must name a city OF the relevant
/// country — one <c>ExistsInCountryAsync</c> query proving existence and parentage together — and a violation
/// is Invalid naming the city field, before anything persists. The rule never filters on activeness (reference
/// checks prove existence, not activeness) and, where the reference is optional, an absent city costs no query.
/// </summary>
public sealed class CityCoherenceValidationTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    // ── Contact create: required pair, checked against the request's own country ─────────────────

    private static (CreateContactCommandHandler handler, Mock<IContactRepository> repository, Mock<ICityRepository> cities)
        ContactHandler(bool cityBelongs)
    {
        var repository = new Mock<IContactRepository>();
        var countries = new Mock<ICountryRepository>();
        var cities = new Mock<ICityRepository>();
        var languages = new Mock<ILanguageRepository>();
        var partners = new Mock<IPartnerRepository>();
        var names = new Mock<IContactCatalogueNameResolver>();

        countries.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        cities.Setup(r => r.ExistsInCountryAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(cityBelongs);
        languages.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        names.Setup(n => n.ResolveForListAsync(It.IsAny<IEnumerable<ContactAggregate>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ContactCatalogueNames.Empty);

        var handler = new CreateContactCommandHandler(
            repository.Object, countries.Object, cities.Object, languages.Object, partners.Object,
            TimeProvider.System, names.Object, new Mock<ITagRepository>().Object);

        return (handler, repository, cities);
    }

    // Wrapped in the batch envelope the create shape requires. These tests only ever submit one entry — the
    // coherence rule under test does not vary with batch size — so `handler.Handle` below always returns
    // exactly one dto.
    private static CreateContactCommand ContactCommand(Guid countryId, Guid cityId) => new([new CreateContactItem(
        "Amina Yusuf", ContactType: "Primary", Email: "amina@acme.org", Phone: "+254700000000",
        CountryId: countryId, CityId: cityId)]);

    private static CreateContactCommand ContactCommand(Guid? countryId, Guid? cityId) => new([new CreateContactItem(
        "Amina Yusuf", ContactType: "Primary", Email: "amina@acme.org", Phone: "+254700000000",
        CountryId: countryId, CityId: cityId)]);

    [Fact]
    public async Task Contact_create_rejects_a_city_of_another_country_naming_the_city_field()
    {
        var (handler, repository, _) = ContactHandler(cityBelongs: false);

        var result = await handler.Handle(ContactCommand(Guid.NewGuid(), Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        // Indexed against the entry's position now that reference validation runs once over the whole batch —
        // "Contacts[0]." is the position a single-item batch always occupies.
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "Contacts[0].CityId");
        repository.Verify(r => r.AddAsync(It.IsAny<ContactAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Contact_create_asks_coherence_of_the_requests_own_country_pair()
    {
        var (handler, repository, cities) = ContactHandler(cityBelongs: true);
        var countryId = Guid.NewGuid();
        var cityId = Guid.NewGuid();
        repository.Setup(r => r.AddAsync(It.IsAny<ContactAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ContactAggregate c, CancellationToken _) => c);

        var result = await handler.Handle(ContactCommand(countryId, cityId), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        cities.Verify(r => r.ExistsInCountryAsync(cityId, countryId, It.IsAny<CancellationToken>()), Times.Once);
    }

    // Both country and city are optional now. A contact carrying a country but no city — or neither — must not
    // pay for a coherence query it never claimed a city that could be incoherent about.
    [Fact]
    public async Task Contact_create_with_a_country_but_no_city_asks_the_catalogue_nothing()
    {
        var (handler, repository, cities) = ContactHandler(cityBelongs: false);
        repository.Setup(r => r.AddAsync(It.IsAny<ContactAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ContactAggregate c, CancellationToken _) => c);

        var result = await handler.Handle(ContactCommand(Guid.NewGuid(), (Guid?)null), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        cities.Verify(r => r.ExistsInCountryAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Contact_create_with_no_location_at_all_asks_the_catalogue_nothing()
    {
        var (handler, repository, cities) = ContactHandler(cityBelongs: false);
        repository.Setup(r => r.AddAsync(It.IsAny<ContactAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ContactAggregate c, CancellationToken _) => c);

        var result = await handler.Handle(ContactCommand((Guid?)null, (Guid?)null), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        cities.Verify(r => r.ExistsInCountryAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── Partner create/update: the pair is the ADDRESS city and the ADDRESS country ──────────────

    private static (Mock<IPartnerRepository> repository, Mock<ICountryRepository> countries, Mock<ICityRepository> cities,
        Mock<IProgramAreaRepository> programAreas, Mock<IPartnerTypeRepository> partnerTypes, Mock<IRedFlagRepository> redFlags)
        PartnerMocks(bool cityBelongs)
    {
        var repository = new Mock<IPartnerRepository>();
        var countries = new Mock<ICountryRepository>();
        var cities = new Mock<ICityRepository>();
        var programAreas = new Mock<IProgramAreaRepository>();
        var partnerTypes = new Mock<IPartnerTypeRepository>();
        var redFlags = new Mock<IRedFlagRepository>();

        countries.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        cities.Setup(r => r.ExistsInCountryAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(cityBelongs);
        programAreas.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        partnerTypes.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        redFlags.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        return (repository, countries, cities, programAreas, partnerTypes, redFlags);
    }

    [Fact]
    public async Task Partner_create_rejects_an_address_city_of_another_country()
    {
        var (repository, countries, cities, programAreas, partnerTypes, redFlags) = PartnerMocks(cityBelongs: false);
        var handler = new CreatePartnerCommandHandler(
            repository.Object, countries.Object, cities.Object, programAreas.Object, partnerTypes.Object,
            redFlags.Object, TimeProvider.System, PartnerTestData.NameResolver().Object,
            new Mock<ITagRepository>().Object);

        var result = await handler.Handle(PartnerTestData.ValidCreateCommand(), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "AddressCityId");
        repository.Verify(r => r.AddAsync(It.IsAny<PartnerAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
        cities.Verify(r => r.ExistsInCountryAsync(
            PartnerTestData.DefaultCityId, PartnerTestData.DefaultCountryId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Partner_update_rejects_an_address_city_of_another_country_before_touching_the_partner()
    {
        var (repository, countries, cities, programAreas, partnerTypes, _) = PartnerMocks(cityBelongs: false);
        var partner = PartnerTestData.ValidPartner();
        repository.Setup(r => r.GetWithReferencesAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(partner);
        var handler = new UpdatePartnerCommandHandler(
            repository.Object, countries.Object, cities.Object, programAreas.Object, partnerTypes.Object,
            new Mock<IContactRepository>().Object, PartnerTestData.NameResolver().Object,
            new StubAggregateChangeProbe(), TimeProvider.System, new Mock<ITagRepository>().Object);

        var result = await handler.Handle(PartnerTestData.ValidUpdateCommand(partner.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "AddressCityId");
        repository.Verify(r => r.UpdateAsync(It.IsAny<PartnerAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── Project create/update: optional city; update checks against the LOADED project's country ─

    private static readonly Guid ProjectCountryId = Guid.NewGuid();
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset End = new(2026, 6, 30, 0, 0, 0, TimeSpan.Zero);

    private static (CreateProjectCommandHandler handler, Mock<IProjectRepository> repository, Mock<ICityRepository> cities)
        CreateProjectHandler(bool cityBelongs)
    {
        var repository = new Mock<IProjectRepository>();
        var projectTypes = new Mock<IProjectTypeRepository>();
        var campaigns = new Mock<ICampaignRepository>();
        var partners = new Mock<IPartnerRepository>();
        var countries = new Mock<ICountryRepository>();
        var cities = new Mock<ICityRepository>();
        var currencies = new Mock<ICurrencyRepository>();
        var campaignTypes = new Mock<ICampaignTypeRepository>();
        var sequence = new Mock<IProjectCodeSequenceRepository>();
        var codeGenerator = new Mock<IProjectCodeGenerator>();
        var names = new Mock<IProjectCatalogueNameResolver>();
        var users = new Mock<IUserDirectory>();

        projectTypes.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        campaigns.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(CampaignAggregate.Create("Ramadan", Now, Guid.NewGuid(), CampaignPeriod.Create(Start, End)));
        partners.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        partners.Setup(r => r.IsAssignableToNewProjectsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        countries.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([Country.Create("Yemen", "YEM")]);
        cities.Setup(r => r.ExistsInCountryAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(cityBelongs);
        currencies.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        campaignTypes.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([CampaignType.Create("Ramadan", "RAM")]);
        sequence.Setup(r => r.GetNextForCampaignAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(1L);
        codeGenerator.Setup(g => g.Compose(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<long>()))
            .Returns("2026-RAM-YEM-01");
        names.Setup(n => n.ResolveAsync(It.IsAny<ProjectAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProjectCatalogueNames.Empty);

        var handler = new CreateProjectCommandHandler(
            repository.Object, projectTypes.Object, campaigns.Object, partners.Object, countries.Object,
            cities.Object, currencies.Object, campaignTypes.Object, sequence.Object, codeGenerator.Object,
            names.Object, users.Object, TimeProvider.System, new Mock<ITagRepository>().Object);

        return (handler, repository, cities);
    }

    private static CreateProjectCommand ProjectCommand(Guid? cityId) => new(
        "Winter Shelter", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ProjectCountryId, 2026,
        IsOngoing: false, Start, End, Priority: null, Guid.NewGuid(), ExchangeRateToBase: 1.5m,
        CityId: cityId, Description: null, ManagerUserId: null);

    [Fact]
    public async Task Project_create_rejects_a_city_of_another_country()
    {
        var (handler, repository, _) = CreateProjectHandler(cityBelongs: false);

        var result = await handler.Handle(ProjectCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "CityId");
        repository.Verify(r => r.AddAsync(It.IsAny<ProjectAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Project_create_without_a_city_asks_the_catalogue_nothing()
    {
        var (handler, _, cities) = CreateProjectHandler(cityBelongs: false);

        var result = await handler.Handle(ProjectCommand(null), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        cities.Verify(r => r.ExistsInCountryAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>The country is immutable on an edit and absent from the update command — so the update's
    /// coherence check MUST run against the loaded row's country, not a request field.</summary>
    [Fact]
    public async Task Project_update_checks_the_city_against_the_loaded_projects_country()
    {
        var project = ProjectAggregate.Create(
            "Winter Shelter", "2026-RAM-YEM-01", 2026, 1, Now, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            ProjectCountryId, ProjectPeriod.Create(Start, End), ProjectPriority.Medium, Guid.NewGuid(), 1.5m);
        var repository = new Mock<IProjectRepository>();
        repository.Setup(r => r.GetWithTagsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(project);
        var partners = new Mock<IPartnerRepository>();
        partners.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        partners.Setup(r => r.IsAssignableToNewProjectsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var cities = new Mock<ICityRepository>();
        cities.Setup(r => r.ExistsInCountryAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        var names = new Mock<IProjectCatalogueNameResolver>();
        var handler = new UpdateProjectCommandHandler(
            repository.Object, partners.Object, cities.Object, names.Object,
            new Mock<IUserDirectory>().Object, TimeProvider.System, new StubAggregateChangeProbe(),
            new Mock<ITagRepository>().Object);
        var cityId = Guid.NewGuid();

        var result = await handler.Handle(
            new UpdateProjectCommand(project.Id, "Renamed", IsOngoing: false, Start, End, Priority: null,
                project.PartnerId, CityId: cityId, Description: null, ManagerUserId: null),
            CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "CityId");
        cities.Verify(r => r.ExistsInCountryAsync(cityId, ProjectCountryId, It.IsAny<CancellationToken>()), Times.Once);
        repository.Verify(r => r.UpdateAsync(It.IsAny<ProjectAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
