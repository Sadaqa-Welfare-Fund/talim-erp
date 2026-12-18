using Moq;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Projects.Mappers;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Projects.ValueObjects;
using CampaignAggregate = Talim.Erp.Srm.Domain.Campaigns.Aggregates.Campaign;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;
using ProjectAggregate = Talim.Erp.Srm.Domain.Projects.Aggregates.Project;

namespace Talim.Erp.Srm.Application.UnitTests;

// Naming the campaign and the partner in a list is only affordable at one lookup per reference for the whole
// page. A projection test cannot see the difference — it is handed a names bag either way — so these count the
// reads and capture the ids asked for.
public sealed class ProjectCatalogueNameResolverReferenceTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid TypeId = Guid.NewGuid();
    private static readonly Guid CountryId = Guid.NewGuid();
    private static readonly Guid CurrencyId = Guid.NewGuid();

    private readonly Mock<ICampaignRepository> _campaigns = new();
    private readonly Mock<IPartnerRepository> _partners = new();

    private List<Guid> _requestedCampaignIds = [];
    private List<Guid> _requestedPartnerIds = [];

    private static ProjectAggregate BuildProject(Guid campaignId, Guid partnerId) => ProjectAggregate.Create(
        "Winter Shelter", "2026-WAS-YEM-01", 2026, 1, Now, TypeId, campaignId, partnerId, CountryId,
        ProjectPeriod.Create(new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero)),
        ProjectPriority.High, CurrencyId, 1.5m);

    private static CampaignAggregate BuildCampaign(string name) => CampaignAggregate.Create(
        name, Now, Guid.NewGuid(),
        CampaignPeriod.Create(new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero)));

    private static PartnerAggregate BuildPartner(string name) => PartnerAggregate.Create(
        name, Now, Guid.NewGuid(),
        EmailAddress.Create("hi@acme.org"),
        PhoneNumber.Create("+61400000000"),
        Address.Create("1 King St", null, Guid.NewGuid(), null, "2000", CountryId));

    private ProjectCatalogueNameResolver Resolver(
        IReadOnlyList<CampaignAggregate>? campaignRows = null, IReadOnlyList<PartnerAggregate>? partnerRows = null)
    {
        var types = new Mock<IProjectTypeRepository>();
        var countries = new Mock<ICountryRepository>();
        var cities = new Mock<ICityRepository>();
        var currencies = new Mock<ICurrencyRepository>();

        types.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        countries.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        cities.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        currencies.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        _campaigns
            .Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .Callback<IEnumerable<Guid>, CancellationToken>((ids, _) => _requestedCampaignIds = ids.ToList())
            .ReturnsAsync(campaignRows ?? []);
        _partners
            .Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .Callback<IEnumerable<Guid>, CancellationToken>((ids, _) => _requestedPartnerIds = ids.ToList())
            .ReturnsAsync(partnerRows ?? []);

        return new ProjectCatalogueNameResolver(
            types.Object, countries.Object, cities.Object, currencies.Object, NoUsers(),
            _campaigns.Object, _partners.Object, new Mock<ITagRepository>().Object);
    }

    /// <summary>A seam that names nobody. These fixtures carry no manager and no pause actor, so the resolver
    /// should never call it — and if it does, an empty map is the same answer the real one would give.</summary>
    private static IUserDisplayNameDirectory NoUsers()
    {
        var users = new Mock<IUserDisplayNameDirectory>();
        users.Setup(u => u.GetDisplayNamesAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, string>());
        return users.Object;
    }

    [Fact]
    public async Task AListPageCostsOneLookupPerReference()
    {
        var campaign = BuildCampaign("Ramadan 2026");
        var partner = BuildPartner("Acme Relief");
        var page = Enumerable.Range(0, 5).Select(_ => BuildProject(campaign.Id, partner.Id)).ToList();

        await Resolver([campaign], [partner]).ResolveForListAsync(page, CancellationToken.None);

        _campaigns.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Once);
        _partners.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task EveryProjectInThePageContributesItsIds()
    {
        var first = BuildProject(Guid.NewGuid(), Guid.NewGuid());
        var second = BuildProject(Guid.NewGuid(), Guid.NewGuid());

        await Resolver().ResolveForListAsync([first, second], CancellationToken.None);

        Assert.Equal([first.CampaignId, second.CampaignId], _requestedCampaignIds);
        Assert.Equal([first.PartnerId, second.PartnerId], _requestedPartnerIds);
    }

    [Fact]
    public async Task ASingleProjectResolvesBothNames()
    {
        var campaign = BuildCampaign("Ramadan 2026");
        var partner = BuildPartner("Acme Relief");
        var project = BuildProject(campaign.Id, partner.Id);

        var names = await Resolver([campaign], [partner]).ResolveAsync(project, CancellationToken.None);

        Assert.Equal("Ramadan 2026", names.NameFor(campaign.Id));
        Assert.Equal("Acme Relief", names.NameFor(partner.Id));
    }

    [Fact]
    public async Task AnEmptyPageIssuesNoLookupAtAll()
    {
        await Resolver().ResolveForListAsync([], CancellationToken.None);

        _campaigns.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
        _partners.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
