using Ardalis.Result;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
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
/// A project may only be put on a partner that is Active AND approved for new projects. The pickers already offer
/// only those partners; these cover the rule itself in the two write paths — create always, and edit only when it
/// MOVES the project to another partner (keeping the partner a project already has is always allowed).
/// </summary>
public sealed class ProjectPartnerAssignabilityTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Start = new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset End = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly Guid TypeId = Guid.NewGuid();
    private static readonly Guid CampaignId = Guid.NewGuid();
    private static readonly Guid CountryId = Guid.NewGuid();
    private static readonly Guid CurrencyId = Guid.NewGuid();
    private static readonly Guid CampaignTypeId = Guid.NewGuid();

    private static readonly Guid UsablePartner = Guid.NewGuid();
    private static readonly Guid ProspectPartner = Guid.NewGuid();
    private static readonly Guid UnknownPartner = Guid.NewGuid();

    /// <summary>Models the repository's contract: an unknown id neither exists nor is assignable; a prospect
    /// exists but is not assignable. Set up explicitly so a fake answering "true" for everything cannot pass.</summary>
    private static Mock<IPartnerRepository> Partners()
    {
        var partners = new Mock<IPartnerRepository>();
        partners.Setup(r => r.ExistsAsync(UsablePartner, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        partners.Setup(r => r.ExistsAsync(ProspectPartner, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        partners.Setup(r => r.ExistsAsync(UnknownPartner, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        partners.Setup(r => r.IsAssignableToNewProjectsAsync(UsablePartner, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        partners.Setup(r => r.IsAssignableToNewProjectsAsync(ProspectPartner, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        partners.Setup(r => r.IsAssignableToNewProjectsAsync(UnknownPartner, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        return partners;
    }

    private static void AssertRejectedNamingPartner<T>(Result<T> result, string messageFragment)
    {
        Assert.Equal(ResultStatus.Invalid, result.Status);
        var error = Assert.Single(result.ValidationErrors, e => e.Identifier == "PartnerId");
        Assert.Contains(messageFragment, error.ErrorMessage);
    }

    // ---------- create ----------

    private static (CreateProjectCommandHandler handler, Mock<IProjectRepository> repository) CreateHandler()
    {
        var repository = new Mock<IProjectRepository>();
        var projectTypes = new Mock<IProjectTypeRepository>();
        var campaigns = new Mock<ICampaignRepository>();
        var countries = new Mock<ICountryRepository>();
        var cities = new Mock<ICityRepository>();
        var currencies = new Mock<ICurrencyRepository>();
        var campaignTypes = new Mock<ICampaignTypeRepository>();
        var sequence = new Mock<IProjectCodeSequenceRepository>();
        var codeGenerator = new Mock<IProjectCodeGenerator>();
        var names = new Mock<IProjectCatalogueNameResolver>();
        var users = new Mock<IUserDirectory>();

        projectTypes.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        campaigns.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(
            CampaignAggregate.Create("Ramadan", Now, CampaignTypeId, CampaignPeriod.Create(Start, End)));
        countries.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([Country.Create("Yemen", "YEM")]);
        currencies.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        campaignTypes.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([CampaignType.Create("Ramadan", "RAM")]);
        sequence.Setup(r => r.GetNextForCampaignAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(1L);
        codeGenerator.Setup(g => g.Compose(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<long>()))
            .Returns("2026-RAM-YEM-01");
        names.Setup(n => n.ResolveAsync(It.IsAny<ProjectAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProjectCatalogueNames.Empty);

        var handler = new CreateProjectCommandHandler(
            repository.Object, projectTypes.Object, campaigns.Object, Partners().Object, countries.Object,
            cities.Object, currencies.Object, campaignTypes.Object, sequence.Object, codeGenerator.Object,
            names.Object, users.Object, TimeProvider.System, new Mock<ITagRepository>().Object);

        return (handler, repository);
    }

    private static CreateProjectCommand CreateCommand(Guid partnerId) => new(
        "Winter Shelter", TypeId, CampaignId, partnerId, CountryId, 2026, IsOngoing: false, Start, End,
        Priority: null, CurrencyId, ExchangeRateToBase: 1.5m, CityId: null, Description: null,
        ManagerUserId: null);

    [Fact]
    public async Task Create_accepts_an_active_approved_partner()
    {
        var (handler, repository) = CreateHandler();

        var result = await handler.Handle(CreateCommand(UsablePartner), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        repository.Verify(r => r.AddAsync(
            It.Is<ProjectAggregate>(p => p.PartnerId == UsablePartner), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Create_rejects_a_partner_that_is_not_usable_yet()
    {
        var (handler, repository) = CreateHandler();

        var result = await handler.Handle(CreateCommand(ProspectPartner), CancellationToken.None);

        AssertRejectedNamingPartner(result, "active and approved");
        repository.Verify(r => r.AddAsync(It.IsAny<ProjectAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_still_reports_an_unknown_partner_as_missing()
    {
        var (handler, repository) = CreateHandler();

        var result = await handler.Handle(CreateCommand(UnknownPartner), CancellationToken.None);

        AssertRejectedNamingPartner(result, "does not exist");
        repository.Verify(r => r.AddAsync(It.IsAny<ProjectAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ---------- update ----------

    /// <summary>A project already delivered by the prospect partner — the case a later suspension or revoked
    /// approval produces.</summary>
    private static (UpdateProjectCommandHandler handler, ProjectAggregate project, Mock<IProjectRepository> repository)
        UpdateHandler(Guid currentPartnerId)
    {
        var project = ProjectAggregate.Create(
            "Winter Shelter", "2026-RAM-YEM-01", 2026, 1, Now, TypeId, CampaignId, currentPartnerId, CountryId,
            ProjectPeriod.Create(Start, End), ProjectPriority.Medium, CurrencyId, 1.5m);

        var repository = new Mock<IProjectRepository>();
        repository.Setup(r => r.GetWithTagsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(project);

        var names = new Mock<IProjectCatalogueNameResolver>();
        names.Setup(n => n.ResolveAsync(It.IsAny<ProjectAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProjectCatalogueNames.Empty);

        var handler = new UpdateProjectCommandHandler(
            repository.Object, Partners().Object, new Mock<ICityRepository>().Object, names.Object,
            new Mock<IUserDirectory>().Object, TimeProvider.System, new StubAggregateChangeProbe(),
            new Mock<ITagRepository>().Object);

        return (handler, project, repository);
    }

    private static UpdateProjectCommand UpdateCommand(Guid projectId, Guid partnerId) => new(
        projectId, "Renamed", IsOngoing: false, Start, End, Priority: null, partnerId,
        CityId: null, Description: null, ManagerUserId: null);

    [Fact]
    public async Task Update_keeps_a_partner_that_is_no_longer_usable()
    {
        var (handler, project, repository) = UpdateHandler(currentPartnerId: ProspectPartner);

        var result = await handler.Handle(UpdateCommand(project.Id, ProspectPartner), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal("Renamed", project.Title);
        repository.Verify(r => r.UpdateAsync(project, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Update_moves_a_project_to_a_usable_partner()
    {
        var (handler, project, _) = UpdateHandler(currentPartnerId: ProspectPartner);

        var result = await handler.Handle(UpdateCommand(project.Id, UsablePartner), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        Assert.Equal(UsablePartner, project.PartnerId);
    }

    [Fact]
    public async Task Update_rejects_moving_a_project_to_a_partner_that_is_not_usable()
    {
        var (handler, project, repository) = UpdateHandler(currentPartnerId: UsablePartner);

        var result = await handler.Handle(UpdateCommand(project.Id, ProspectPartner), CancellationToken.None);

        AssertRejectedNamingPartner(result, "active and approved");
        Assert.Equal(UsablePartner, project.PartnerId);
        Assert.Equal("Winter Shelter", project.Title);
        repository.Verify(r => r.UpdateAsync(It.IsAny<ProjectAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
