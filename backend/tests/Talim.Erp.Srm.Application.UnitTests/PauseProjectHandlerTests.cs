using Ardalis.Result;
using Moq;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Projects.Commands.SetProjectPause;
using Talim.Erp.Srm.Application.Features.Projects.Mappers;
using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Projects.ValueObjects;
using ProjectAggregate = Talim.Erp.Srm.Domain.Projects.Aggregates.Project;

namespace Talim.Erp.Srm.Application.UnitTests;

public class SetProjectPauseValidatorTests
{
    private readonly SetProjectPauseCommandValidator _v = new();

    [Fact]
    public void Pause_NoReason_Passes() =>
        Assert.True(_v.Validate(new SetProjectPauseCommand(Guid.NewGuid(), true, null)).IsValid);

    [Fact]
    public void Pause_WithReason_Passes() =>
        Assert.True(_v.Validate(new SetProjectPauseCommand(Guid.NewGuid(), true, "donor froze")).IsValid);

    [Fact]
    public void Resume_NoReason_Passes() =>
        Assert.True(_v.Validate(new SetProjectPauseCommand(Guid.NewGuid(), false, null)).IsValid);
}

public class SetProjectPauseHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid Actor = Guid.NewGuid();
    private readonly Mock<IProjectRepository> _repository = new();
    private readonly Mock<IProjectCatalogueNameResolver> _names = new();
    private readonly Mock<ICurrentUserContext> _currentUser = new();

    public SetProjectPauseHandlerTests()
    {
        _names.Setup(n => n.ResolveAsync(It.IsAny<ProjectAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProjectCatalogueNames.Empty);
        _currentUser.Setup(c => c.LocalUserId).Returns(Actor);
    }

    // Draft cannot be paused; Submit to reach Proposal.
    private static ProjectAggregate LiveProject()
    {
        var p = ProjectAggregate.Create(
            "Winter Shelter", "2026-RAM-YEM-01", 2026, 1, Now, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            ProjectPeriod.Create(new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero)),
            ProjectPriority.High, Guid.NewGuid(), 1.5m);
        p.Submit(Now);
        return p;
    }

    private SetProjectPauseCommandHandler Handler() =>
        new(_repository.Object, _names.Object, _currentUser.Object, TimeProvider.System);

    private void Load(ProjectAggregate p) =>
        _repository.Setup(r => r.GetWithTagsAsync(p.Id, It.IsAny<CancellationToken>())).ReturnsAsync(p);

    [Fact]
    public async Task Missing_ReturnsNotFound()
    {
        _repository.Setup(r => r.GetWithTagsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ProjectAggregate?)null);

        var result = await Handler().Handle(new SetProjectPauseCommand(Guid.NewGuid(), true, "x"), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task Pause_WithReason_StampsAudit()
    {
        var project = LiveProject();
        Load(project);

        var result = await Handler().Handle(new SetProjectPauseCommand(project.Id, true, "donor froze"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.IsPaused);
        Assert.Equal("donor froze", result.Value.PauseReason);
        Assert.Equal(Actor, result.Value.PausedBy!.Id);
        Assert.True(project.IsPaused);
    }

    [Fact]
    public async Task Pause_NoReason_Succeeds_ReasonNull()
    {
        var project = LiveProject();
        Load(project);

        var result = await Handler().Handle(new SetProjectPauseCommand(project.Id, true, null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.IsPaused);
        Assert.Null(result.Value.PauseReason);
    }

    [Fact]
    public async Task Resume_ClearsPause_IgnoresReason()
    {
        var project = LiveProject();
        project.Pause("frozen", Actor, Now);
        Load(project);

        // A reason supplied with isPaused=false is ignored.
        var result = await Handler().Handle(new SetProjectPauseCommand(project.Id, false, "whatever"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.IsPaused);
        Assert.Null(result.Value.PauseReason);
        Assert.False(project.IsPaused);
    }

    /// <summary>The naming is not a read-only concern: a write whose mutation touches neither reference still
    /// returns the whole project, and must return it named.</summary>
    [Fact]
    public async Task Pause_ReturnsCampaignAndPartnerNamed()
    {
        var project = LiveProject();
        Load(project);
        _names.Setup(n => n.ResolveAsync(It.IsAny<ProjectAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProjectCatalogueNames.From(
            [
                (project.CampaignId, "Ramadan 2026"),
                (project.PartnerId, "Acme Relief"),
            ]));

        var result = await Handler().Handle(new SetProjectPauseCommand(project.Id, true, "donor froze"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(project.CampaignId, result.Value.Campaign.Id);
        Assert.Equal("Ramadan 2026", result.Value.Campaign.Name);
        Assert.Equal(project.PartnerId, result.Value.Partner.Id);
        Assert.Equal("Acme Relief", result.Value.Partner.Name);
    }
}
