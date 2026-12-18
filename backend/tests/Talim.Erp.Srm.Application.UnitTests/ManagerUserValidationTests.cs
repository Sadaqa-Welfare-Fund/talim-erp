using Ardalis.Result;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Campaigns.Commands.CreateCampaign;
using Talim.Erp.Srm.Application.Features.Campaigns.Commands.UpdateCampaign;
using Talim.Erp.Srm.Application.Features.Campaigns.Mappers;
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
using ProjectAggregate = Talim.Erp.Srm.Domain.Projects.Aggregates.Project;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The manager id names a user in Identity, so it is reached through the cross-module <c>IUserDirectory</c> seam
/// instead of a repository — but it is the same existence rule the four write paths already apply to every other
/// id. These cover all four: project create/update and campaign create/update.
/// </summary>
public sealed class ManagerUserValidationTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Start = new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset End = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly Guid TypeId = Guid.NewGuid();
    private static readonly Guid CampaignId = Guid.NewGuid();
    private static readonly Guid PartnerId = Guid.NewGuid();
    private static readonly Guid CountryId = Guid.NewGuid();
    private static readonly Guid CurrencyId = Guid.NewGuid();
    private static readonly Guid CampaignTypeId = Guid.NewGuid();

    private static readonly Guid ActiveManager = Guid.NewGuid();
    private static readonly Guid InactiveManager = Guid.NewGuid();
    private static readonly Guid UnknownManager = Guid.NewGuid();

    /// <summary>
    /// Models the seam's actual contract: true only for a mirrored AND active user. The inactive id is set up
    /// explicitly so a fake that answered "exists" would not accidentally satisfy these tests.
    /// </summary>
    private static Mock<IUserDirectory> Directory()
    {
        var users = new Mock<IUserDirectory>();
        users.Setup(u => u.IsActiveUserAsync(ActiveManager, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        users.Setup(u => u.IsActiveUserAsync(InactiveManager, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        users.Setup(u => u.IsActiveUserAsync(UnknownManager, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        return users;
    }

    private static void AssertRejectedNamingManager<T>(Result<T> result)
    {
        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "ManagerUserId");
    }

    // ---------- project create ----------

    private static CampaignAggregate SampleCampaign() => CampaignAggregate.Create(
        "Ramadan", Now, CampaignTypeId, CampaignPeriod.Create(Start, End));

    private static (CreateProjectCommandHandler handler, Mock<IProjectRepository> repository, Mock<IUserDirectory> users)
        CreateProjectHandler()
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
        var users = Directory();

        projectTypes.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        campaigns.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(SampleCampaign());
        partners.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        partners.Setup(r => r.IsAssignableToNewProjectsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        countries.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([Country.Create("Yemen", "YEM")]);
        cities.Setup(r => r.ExistsInCountryAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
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

        return (handler, repository, users);
    }

    private static CreateProjectCommand CreateProjectCommand(Guid? managerUserId) => new(
        "Winter Shelter", TypeId, CampaignId, PartnerId, CountryId, 2026, IsOngoing: false, Start, End,
        Priority: null, CurrencyId, ExchangeRateToBase: 1.5m, CityId: null, Description: null,
        ManagerUserId: managerUserId);

    [Fact]
    public async Task Project_create_accepts_an_active_manager()
    {
        var (handler, repository, _) = CreateProjectHandler();

        var result = await handler.Handle(CreateProjectCommand(ActiveManager), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        repository.Verify(r => r.AddAsync(
            It.Is<ProjectAggregate>(p => p.ManagerUserId == ActiveManager), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Project_create_rejects_an_unknown_manager()
    {
        var (handler, repository, _) = CreateProjectHandler();

        var result = await handler.Handle(CreateProjectCommand(UnknownManager), CancellationToken.None);

        AssertRejectedNamingManager(result);
        repository.Verify(r => r.AddAsync(It.IsAny<ProjectAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Project_create_rejects_an_inactive_manager()
    {
        var (handler, repository, _) = CreateProjectHandler();

        var result = await handler.Handle(CreateProjectCommand(InactiveManager), CancellationToken.None);

        AssertRejectedNamingManager(result);
        repository.Verify(r => r.AddAsync(It.IsAny<ProjectAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Project_create_without_a_manager_asks_the_directory_nothing()
    {
        var (handler, repository, users) = CreateProjectHandler();

        var result = await handler.Handle(CreateProjectCommand(null), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        repository.Verify(r => r.AddAsync(
            It.Is<ProjectAggregate>(p => p.ManagerUserId == null), It.IsAny<CancellationToken>()), Times.Once);
        users.Verify(u => u.IsActiveUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ---------- project update ----------

    private static ProjectAggregate SampleProject() => ProjectAggregate.Create(
        "Winter Shelter", "2026-RAM-YEM-01", 2026, 1, Now, TypeId, CampaignId, PartnerId, CountryId,
        ProjectPeriod.Create(Start, End), ProjectPriority.Medium, CurrencyId, 1.5m);

    private static (UpdateProjectCommandHandler handler, ProjectAggregate project, Mock<IUserDirectory> users)
        UpdateProjectHandler()
    {
        var project = SampleProject();

        var repository = new Mock<IProjectRepository>();
        repository.Setup(r => r.GetWithTagsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(project);

        var partners = new Mock<IPartnerRepository>();
        partners.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        partners.Setup(r => r.IsAssignableToNewProjectsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var names = new Mock<IProjectCatalogueNameResolver>();
        names.Setup(n => n.ResolveAsync(It.IsAny<ProjectAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProjectCatalogueNames.Empty);

        var users = Directory();

        var cities = new Mock<ICityRepository>();
        cities.Setup(r => r.ExistsInCountryAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var handler = new UpdateProjectCommandHandler(
            repository.Object, partners.Object, cities.Object, names.Object, users.Object, TimeProvider.System,
            new StubAggregateChangeProbe(), new Mock<ITagRepository>().Object);

        return (handler, project, users);
    }

    private static UpdateProjectCommand UpdateProjectCommand(Guid projectId, Guid? managerUserId) => new(
        projectId, "Renamed", IsOngoing: false, Start, End, Priority: null, PartnerId,
        CityId: null, Description: null, ManagerUserId: managerUserId);

    [Fact]
    public async Task Project_update_accepts_an_active_manager()
    {
        var (handler, project, _) = UpdateProjectHandler();

        var result = await handler.Handle(UpdateProjectCommand(project.Id, ActiveManager), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal(ActiveManager, project.ManagerUserId);
    }

    [Theory]
    [MemberData(nameof(RejectedManagers))]
    public async Task Project_update_rejects_a_bad_manager_before_touching_the_aggregate(Guid managerUserId)
    {
        var (handler, project, _) = UpdateProjectHandler();
        var originalTitle = project.Title;

        var result = await handler.Handle(UpdateProjectCommand(project.Id, managerUserId), CancellationToken.None);

        AssertRejectedNamingManager(result);
        // The check runs before SetDetails, so nothing on the aggregate moved.
        Assert.Equal(originalTitle, project.Title);
        Assert.Null(project.ManagerUserId);
    }

    [Fact]
    public async Task Project_update_keeping_a_manager_who_was_since_deactivated_is_accepted()
    {
        var (handler, project, users) = UpdateProjectHandler();
        project.SetDetails(project.Title, project.Priority, PartnerId, null, null, InactiveManager, null, null, Now);

        var result = await handler.Handle(UpdateProjectCommand(project.Id, InactiveManager), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal("Renamed", project.Title);
        Assert.Equal(InactiveManager, project.ManagerUserId);
        users.Verify(u => u.IsActiveUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Project_update_without_a_manager_asks_the_directory_nothing()
    {
        var (handler, project, users) = UpdateProjectHandler();

        var result = await handler.Handle(UpdateProjectCommand(project.Id, null), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Null(project.ManagerUserId);
        users.Verify(u => u.IsActiveUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ---------- campaign create ----------

    private static (CreateCampaignCommandHandler handler, Mock<ICampaignRepository> repository, Mock<IUserDirectory> users)
        CreateCampaignHandler()
    {
        var repository = new Mock<ICampaignRepository>();
        var campaignTypes = new Mock<ICampaignTypeRepository>();
        campaignTypes.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var names = new Mock<ICampaignCatalogueNameResolver>();
        names.Setup(n => n.ResolveAsync(It.IsAny<CampaignAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(CampaignCatalogueNames.Empty);

        var users = Directory();

        var handler = new CreateCampaignCommandHandler(
            repository.Object, campaignTypes.Object, users.Object, TimeProvider.System, names.Object,
            new Mock<ITagRepository>().Object);

        return (handler, repository, users);
    }

    private static CreateCampaignCommand CreateCampaignCommand(Guid? managerUserId) => new(
        "Ramadan 2026", CampaignTypeId, Start, End, Description: null, ManagerUserId: managerUserId);

    [Fact]
    public async Task Campaign_create_accepts_an_active_manager()
    {
        var (handler, repository, _) = CreateCampaignHandler();

        var result = await handler.Handle(CreateCampaignCommand(ActiveManager), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        repository.Verify(r => r.AddAsync(
            It.Is<CampaignAggregate>(c => c.ManagerUserId == ActiveManager), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [MemberData(nameof(RejectedManagers))]
    public async Task Campaign_create_rejects_a_bad_manager(Guid managerUserId)
    {
        var (handler, repository, _) = CreateCampaignHandler();

        var result = await handler.Handle(CreateCampaignCommand(managerUserId), CancellationToken.None);

        AssertRejectedNamingManager(result);
        repository.Verify(r => r.AddAsync(It.IsAny<CampaignAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Campaign_create_without_a_manager_asks_the_directory_nothing()
    {
        var (handler, repository, users) = CreateCampaignHandler();

        var result = await handler.Handle(CreateCampaignCommand(null), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        repository.Verify(r => r.AddAsync(
            It.Is<CampaignAggregate>(c => c.ManagerUserId == null), It.IsAny<CancellationToken>()), Times.Once);
        users.Verify(u => u.IsActiveUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ---------- campaign update ----------

    private static (UpdateCampaignCommandHandler handler, CampaignAggregate campaign, Mock<IUserDirectory> users)
        UpdateCampaignHandler()
    {
        var campaign = SampleCampaign();

        var repository = new Mock<ICampaignRepository>();
        repository.Setup(r => r.GetWithTagsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(campaign);

        var campaignTypes = new Mock<ICampaignTypeRepository>();
        campaignTypes.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var names = new Mock<ICampaignCatalogueNameResolver>();
        names.Setup(n => n.ResolveAsync(It.IsAny<CampaignAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(CampaignCatalogueNames.Empty);

        var users = Directory();

        var handler = new UpdateCampaignCommandHandler(
            repository.Object, campaignTypes.Object, users.Object, names.Object, TimeProvider.System,
            new StubAggregateChangeProbe(), new Mock<ITagRepository>().Object);

        return (handler, campaign, users);
    }

    private static UpdateCampaignCommand UpdateCampaignCommand(Guid campaignId, Guid? managerUserId) => new(
        campaignId, "Renamed", CampaignTypeId, Start, End, Description: null, ManagerUserId: managerUserId);

    [Fact]
    public async Task Campaign_update_accepts_an_active_manager()
    {
        var (handler, campaign, _) = UpdateCampaignHandler();

        var result = await handler.Handle(UpdateCampaignCommand(campaign.Id, ActiveManager), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal(ActiveManager, campaign.ManagerUserId);
    }

    [Theory]
    [MemberData(nameof(RejectedManagers))]
    public async Task Campaign_update_rejects_a_bad_manager_before_touching_the_aggregate(Guid managerUserId)
    {
        var (handler, campaign, _) = UpdateCampaignHandler();
        var originalName = campaign.Name;

        var result = await handler.Handle(UpdateCampaignCommand(campaign.Id, managerUserId), CancellationToken.None);

        AssertRejectedNamingManager(result);
        Assert.Equal(originalName, campaign.Name);
        Assert.Null(campaign.ManagerUserId);
    }

    [Fact]
    public async Task Campaign_update_keeping_a_manager_who_was_since_deactivated_is_accepted()
    {
        var (handler, campaign, users) = UpdateCampaignHandler();
        campaign.SetManager(InactiveManager, Now);

        var result = await handler.Handle(UpdateCampaignCommand(campaign.Id, InactiveManager), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal("Renamed", campaign.Name);
        Assert.Equal(InactiveManager, campaign.ManagerUserId);
        users.Verify(u => u.IsActiveUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Campaign_update_without_a_manager_asks_the_directory_nothing()
    {
        var (handler, campaign, users) = UpdateCampaignHandler();

        var result = await handler.Handle(UpdateCampaignCommand(campaign.Id, null), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Null(campaign.ManagerUserId);
        users.Verify(u => u.IsActiveUserAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // Unknown and inactive are kept as distinct cases on purpose: a directory fake that only modelled
    // "exists" would pass the unknown case and quietly let a deactivated user through.
    public static TheoryData<Guid> RejectedManagers() => new() { UnknownManager, InactiveManager };
}
