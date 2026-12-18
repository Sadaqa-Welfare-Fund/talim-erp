using Ardalis.Result;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Projects.Commands.ChangeProjectStatus;
using Talim.Erp.Srm.Application.Features.Projects.Commands.CreateProject;
using Talim.Erp.Srm.Application.Features.Projects.Commands.SetProjectPause;
using Talim.Erp.Srm.Application.Features.Projects.Commands.UpdateProject;
using Talim.Erp.Srm.Application.Features.Projects.Mappers;
using Talim.Erp.Srm.Application.Features.Projects.Queries.GetProject;
using Talim.Erp.Srm.Application.Features.Projects.Queries.ListProjects;
using Talim.Erp.Srm.Application.Features.Projects.Services;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Projects.ValueObjects;
using CampaignAggregate = Talim.Erp.Srm.Domain.Campaigns.Aggregates.Campaign;
using ProjectAggregate = Talim.Erp.Srm.Domain.Projects.Aggregates.Project;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// Project tags through the shared tag core: existence and rule A (a retired tag may not be newly assigned, a
/// held one is kept) on both writes, the cap on every request naming tags, and every full response — read,
/// write, status change and pause — naming them. The full reads load through <c>GetWithTagsAsync</c>: the root
/// alone would answer with no tags, and an edit would see every held tag as new.
/// </summary>
public class ProjectTagsTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Start = new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset End = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid PartnerId = Guid.NewGuid();

    private readonly Mock<IProjectRepository> _repository = new();
    private readonly Mock<IProjectTypeRepository> _projectTypes = new();
    private readonly Mock<ICampaignRepository> _campaigns = new();
    private readonly Mock<IPartnerRepository> _partners = new();
    private readonly Mock<ICountryRepository> _countries = new();
    private readonly Mock<ICityRepository> _cities = new();
    private readonly Mock<ICurrencyRepository> _currencies = new();
    private readonly Mock<ICampaignTypeRepository> _campaignTypes = new();
    private readonly Mock<IProjectCodeSequenceRepository> _sequence = new();
    private readonly Mock<IProjectCodeGenerator> _codes = new();
    private readonly Mock<IProjectCatalogueNameResolver> _names = new();
    private readonly Mock<IUserDirectory> _users = new();
    private readonly Mock<ICurrentUserContext> _currentUser = new();
    private readonly Mock<ITagRepository> _tags = new();

    public ProjectTagsTests()
    {
        _projectTypes.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _campaigns.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(
            CampaignAggregate.Create("Ramadan", Now, Guid.NewGuid(), CampaignPeriod.Create(Start, End)));
        _partners.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _partners.Setup(r => r.IsAssignableToNewProjectsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _countries.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([Country.Create("Yemen", "YEM")]);
        _currencies.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _campaignTypes.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([CampaignType.Create("Ramadan", "RAM")]);
        _sequence.Setup(r => r.GetNextForCampaignAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(1L);
        _codes.Setup(g => g.Compose(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<long>()))
            .Returns("2026-RAM-YEM-01");
        _names.Setup(n => n.ResolveAsync(It.IsAny<ProjectAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProjectCatalogueNames.Empty);
        _repository.Setup(r => r.AddAsync(It.IsAny<ProjectAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ProjectAggregate p, CancellationToken _) => p);
        _repository.Setup(r => r.UpdateAsync(It.IsAny<ProjectAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
    }

    private void KnownTags(params Tag[] known) =>
        _tags.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<Guid> ids, CancellationToken _) =>
                known.Where(t => ids.Contains(t.Id)).ToList());

    private CreateProjectCommandHandler CreateHandler() =>
        new(_repository.Object, _projectTypes.Object, _campaigns.Object, _partners.Object, _countries.Object,
            _cities.Object, _currencies.Object, _campaignTypes.Object, _sequence.Object, _codes.Object,
            _names.Object, _users.Object, TimeProvider.System, _tags.Object);

    private UpdateProjectCommandHandler UpdateHandler() =>
        new(_repository.Object, _partners.Object, _cities.Object, _names.Object, _users.Object, TimeProvider.System,
            new StubAggregateChangeProbe(), _tags.Object);

    private static CreateProjectCommand Create(params Guid[] tagIds) => new(
        "Wells", Guid.NewGuid(), Guid.NewGuid(), PartnerId, Guid.NewGuid(), 2026, IsOngoing: false, Start, End,
        Priority: null, Guid.NewGuid(), ExchangeRateToBase: 1.5m, TagIds: tagIds);

    private static UpdateProjectCommand Update(Guid id, IReadOnlyList<Guid>? tagIds = null) =>
        new(id, "Wells", IsOngoing: false, Start, End, PartnerId: PartnerId, TagIds: tagIds);

    private static ProjectAggregate NewProject() => ProjectAggregate.Create(
        "Wells", "2026-RAM-YEM-01", 2026, 1, Now, Guid.NewGuid(), Guid.NewGuid(), PartnerId, Guid.NewGuid(),
        ProjectPeriod.Create(Start, End), ProjectPriority.Low, Guid.NewGuid(), 1.5m);

    /// <summary>Seeded behind <c>GetWithTagsAsync</c> only — a handler still reaching for <c>GetByIdAsync</c>
    /// finds nothing.</summary>
    private ProjectAggregate Seeded(params Guid[] tagIds)
    {
        var project = NewProject();
        project.SetTags(tagIds);
        _repository.Setup(r => r.GetWithTagsAsync(project.Id, It.IsAny<CancellationToken>())).ReturnsAsync(project);
        return project;
    }

    // ── Create ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task Create_WithKnownTags_CarriesThem()
    {
        var a = Tag.Create("Donor");
        KnownTags(a);

        var result = await CreateHandler().Handle(Create(a.Id, a.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal([a.Id.ToString()], result.Value.Tags.Select(t => t.Id));
    }

    [Fact]
    public async Task Create_WithAnUnknownTag_ReturnsInvalidAndAddsNothing()
    {
        KnownTags();

        var result = await CreateHandler().Handle(Create(Guid.NewGuid()), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        var error = Assert.Single(result.ValidationErrors);
        Assert.Equal("TagIds", error.Identifier);
        Assert.Equal(TagAssignment.UnknownTagsMessage, error.ErrorMessage);
        _repository.Verify(r => r.AddAsync(It.IsAny<ProjectAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>Checked before the code sequence is drawn: a refused create must not burn a project number.</summary>
    [Fact]
    public async Task Create_WithARetiredTag_ReturnsInvalidBeforeDrawingACode()
    {
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(retired);

        var result = await CreateHandler().Handle(Create(retired.Id), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.ErrorMessage == TagAssignment.RetiredTagsMessage);
        _sequence.Verify(r => r.GetNextForCampaignAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_NamingNoTags_LooksNothingUp()
    {
        var result = await CreateHandler().Handle(Create(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _tags.Verify(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── Update ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task Update_KeepingAHeldRetiredTag_Succeeds()
    {
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(retired);
        var project = Seeded(retired.Id);

        var result = await UpdateHandler().Handle(Update(project.Id, [retired.Id]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal([retired.Id], project.TagIds);
    }

    [Fact]
    public async Task Update_AddingARetiredTag_ReturnsInvalidAndLeavesTheProject()
    {
        var held = Tag.Create("Donor");
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(held, retired);
        var project = Seeded(held.Id);

        var result = await UpdateHandler().Handle(
            Update(project.Id, [held.Id, retired.Id]) with { Title = "Renamed" }, CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "TagIds");
        Assert.Equal([held.Id], project.TagIds);
        Assert.Equal("Wells", project.Title);
        _repository.Verify(r => r.UpdateAsync(It.IsAny<ProjectAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>Full replace, the existing project-update contract: an omitted list clears its slice.</summary>
    [Fact]
    public async Task Update_OmittingTagIds_ClearsThem()
    {
        var project = Seeded(Guid.NewGuid());

        var result = await UpdateHandler().Handle(Update(project.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(project.TagIds);
    }

    // ── Full reads name the tags ─────────────────────────────────────────────

    private void NamesTags(params Tag[] tags) =>
        _names.Setup(n => n.ResolveAsync(It.IsAny<ProjectAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProjectCatalogueNames.From(tags.Select(t => (t.Id, t.Name))));

    [Fact]
    public async Task Get_LoadsTheTagsAndNamesThem()
    {
        var tag = Tag.Create("Donor");
        NamesTags(tag);
        var project = Seeded(tag.Id);

        var result = await new GetProjectQueryHandler(_repository.Object, _names.Object, TimeProvider.System)
            .Handle(new GetProjectQuery(project.Id), CancellationToken.None);

        var named = Assert.Single(result.Value.Tags);
        Assert.Equal((tag.Id.ToString(), "Donor"), (named.Id, named.Name));
    }

    [Fact]
    public async Task ChangeStatus_AnswersWithTheTagsStillNamed()
    {
        var tag = Tag.Create("Donor");
        NamesTags(tag);
        var project = Seeded(tag.Id);

        var result = await new ChangeProjectStatusCommandHandler(
                _repository.Object, _names.Object, _currentUser.Object, TimeProvider.System)
            .Handle(new ChangeProjectStatusCommand(project.Id, "Proposal", null), CancellationToken.None);

        Assert.Equal([tag.Id.ToString()], result.Value.Tags.Select(t => t.Id));
    }

    [Fact]
    public async Task Pause_AnswersWithTheTagsStillNamed()
    {
        var tag = Tag.Create("Donor");
        NamesTags(tag);
        var project = Seeded(tag.Id);
        project.Submit(Now);
        project.Approve(null, Now);
        project.Start(Now); // only running work pauses

        var result = await new SetProjectPauseCommandHandler(
                _repository.Object, _names.Object, _currentUser.Object, TimeProvider.System)
            .Handle(new SetProjectPauseCommand(project.Id, true, "Rains"), CancellationToken.None);

        Assert.Equal([tag.Id.ToString()], result.Value.Tags.Select(t => t.Id));
    }

    [Fact]
    public void The_wire_response_carries_the_tags()
    {
        var tag = Tag.Create("Donor");
        var project = NewProject();
        project.SetTags([tag.Id]);

        var response = ProjectMappers.ToResponse(
            ProjectMappers.ToDto(project, ProjectCatalogueNames.From([(tag.Id, tag.Name)]), Now));

        var item = Assert.Single(response.Tags);
        Assert.Equal((tag.Id.ToString(), "Donor"), (item.Id, item.Name));
    }

    // ── Resolver ─────────────────────────────────────────────────────────────

    private ProjectCatalogueNameResolver Resolver()
    {
        _projectTypes.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _currencies.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _countries.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _campaigns.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _partners.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
        return new(_projectTypes.Object, _countries.Object, _cities.Object, _currencies.Object,
            new Mock<IUserDisplayNameDirectory>().Object, _campaigns.Object, _partners.Object, _tags.Object);
    }

    [Fact]
    public async Task Resolver_NamesTheTags_RetiredOnesToo()
    {
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(retired);
        var project = NewProject();
        project.SetTags([retired.Id]);

        var names = await Resolver().ResolveAsync(project, CancellationToken.None);

        Assert.Equal("Legacy", names.NameFor(retired.Id));
    }

    [Fact]
    public async Task Resolver_WithNoTags_LooksNothingUp()
    {
        await Resolver().ResolveAsync(NewProject(), CancellationToken.None);

        _tags.Verify(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>The list row carries no tags, so a page costs no tag lookup.</summary>
    [Fact]
    public async Task Resolver_ForAList_LooksNoTagsUp()
    {
        var project = NewProject();
        project.SetTags([Guid.NewGuid()]);

        await Resolver().ResolveForListAsync([project], CancellationToken.None);

        _tags.Verify(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    // ── List ─────────────────────────────────────────────────────────────────

    [Fact]
    public async Task List_HandsTheTagsToTheSpecification()
    {
        var tag = Guid.NewGuid();
        Ardalis.Specification.ISpecification<ProjectAggregate>? captured = null;
        _repository.Setup(r => r.ListAsync(It.IsAny<Ardalis.Specification.ISpecification<ProjectAggregate>>(), It.IsAny<CancellationToken>()))
            .Callback<Ardalis.Specification.ISpecification<ProjectAggregate>, CancellationToken>((s, _) => captured = s)
            .ReturnsAsync([]);
        _names.Setup(n => n.ResolveForListAsync(It.IsAny<IEnumerable<ProjectAggregate>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProjectCatalogueNames.Empty);
        var tagged = NewProject();
        tagged.SetTags([tag]);

        await new ListProjectsQueryHandler(_repository.Object, _names.Object, TimeProvider.System)
            .Handle(new ListProjectsQuery(TagIds: [tag]), CancellationToken.None);

        Assert.True(captured!.IsSatisfiedBy(tagged));
        Assert.False(captured.IsSatisfiedBy(NewProject()));
    }

    // ── Cap ──────────────────────────────────────────────────────────────────

    private static List<Guid> Ids(int count) => Enumerable.Range(0, count).Select(_ => Guid.NewGuid()).ToList();

    [Fact]
    public void Every_request_naming_tags_rejects_more_than_the_cap()
    {
        var over = Ids(TagAssignment.MaxTagsPerRecord + 1);

        Assert.Contains(new CreateProjectCommandValidator(TimeProvider.System).Validate(Create([.. over])).Errors,
            e => e.PropertyName == "TagIds");
        Assert.Contains(new UpdateProjectCommandValidator().Validate(Update(Guid.NewGuid(), over)).Errors,
            e => e.PropertyName == "TagIds");
        Assert.Contains(new ListProjectsQueryValidator().Validate(new ListProjectsQuery(TagIds: over)).Errors,
            e => e.PropertyName == "TagIds");
    }

    [Fact]
    public void The_cap_counts_distinct_tags()
    {
        var id = Guid.NewGuid();
        var repeated = Enumerable.Repeat(id, TagAssignment.MaxTagsPerRecord + 5).ToList();

        Assert.DoesNotContain(new UpdateProjectCommandValidator().Validate(Update(Guid.NewGuid(), repeated)).Errors,
            e => e.PropertyName == "TagIds");
    }
}
