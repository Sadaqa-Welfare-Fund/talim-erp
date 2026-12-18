using Ardalis.Result;
using Moq;
using Talim.Erp.SharedKernel.Exceptions;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Projects.Commands.ChangeProjectStatus;
using Talim.Erp.Srm.Application.Features.Projects.Mappers;
using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Projects.ValueObjects;
using ProjectAggregate = Talim.Erp.Srm.Domain.Projects.Aggregates.Project;

namespace Talim.Erp.Srm.Application.UnitTests;

public class ChangeProjectStatusValidatorTests
{
    private readonly ChangeProjectStatusCommandValidator _v = new();

    [Fact]
    public void UnknownStatus_Fails() =>
        Assert.False(_v.Validate(new ChangeProjectStatusCommand(Guid.NewGuid(), "Nonsense", null)).IsValid);

    [Fact]
    public void Rejected_WithoutReason_Fails() =>
        Assert.False(_v.Validate(new ChangeProjectStatusCommand(Guid.NewGuid(), "Rejected", null)).IsValid);

    [Fact]
    public void Rejected_WithReason_Passes() =>
        Assert.True(_v.Validate(new ChangeProjectStatusCommand(Guid.NewGuid(), "Rejected", "bad budget")).IsValid);

    [Fact]
    public void Cancelled_WithoutReason_Passes() =>
        Assert.True(_v.Validate(new ChangeProjectStatusCommand(Guid.NewGuid(), "Cancelled", null)).IsValid);

    [Fact]
    public void Planned_WithoutReason_Passes() =>
        Assert.True(_v.Validate(new ChangeProjectStatusCommand(Guid.NewGuid(), "Planned", null)).IsValid);
}

public class ChangeProjectStatusHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid Actor = Guid.NewGuid();
    private readonly Mock<IProjectRepository> _repository = new();
    private readonly Mock<IProjectCatalogueNameResolver> _names = new();
    private readonly Mock<ICurrentUserContext> _currentUser = new();

    public ChangeProjectStatusHandlerTests()
    {
        _names.Setup(n => n.ResolveAsync(It.IsAny<ProjectAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProjectCatalogueNames.Empty);
        _currentUser.Setup(c => c.LocalUserId).Returns(Actor);
    }

    private static ProjectAggregate Project() => ProjectAggregate.Create(
        "Winter Shelter", "2026-RAM-YEM-01", 2026, 1, Now, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        ProjectPeriod.Create(new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero)),
        ProjectPriority.High, Guid.NewGuid(), 1.5m);

    private ChangeProjectStatusCommandHandler Handler() =>
        new(_repository.Object, _names.Object, _currentUser.Object, TimeProvider.System);

    private void Load(ProjectAggregate project) =>
        _repository.Setup(r => r.GetWithTagsAsync(project.Id, It.IsAny<CancellationToken>())).ReturnsAsync(project);

    [Fact]
    public async Task Missing_ReturnsNotFound()
    {
        _repository.Setup(r => r.GetWithTagsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ProjectAggregate?)null);

        var result = await Handler().Handle(new ChangeProjectStatusCommand(Guid.NewGuid(), "Proposal", null), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task Proposal_RoutesToSubmit()
    {
        var project = Project(); // Draft
        Load(project);

        var result = await Handler().Handle(new ChangeProjectStatusCommand(project.Id, "Proposal", null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(ProjectStatus.Proposal, project.Status);
    }

    [Fact]
    public async Task Planned_RoutesToApprove_StampsActor()
    {
        var project = Project();
        project.Submit(Now); // Proposal
        Load(project);

        var result = await Handler().Handle(new ChangeProjectStatusCommand(project.Id, "Planned", null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(ProjectStatus.Planned, project.Status);
        Assert.Equal(Actor, project.ApprovedByUserId);
    }

    [Fact]
    public async Task Rejected_RoutesToReject_StampsReason()
    {
        var project = Project();
        project.Submit(Now);
        Load(project);

        var result = await Handler().Handle(new ChangeProjectStatusCommand(project.Id, "Rejected", "bad budget"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(ProjectStatus.Rejected, project.Status);
        Assert.Equal("bad budget", project.RejectionReason);
    }

    [Fact]
    public async Task Cancelled_WithoutReason_Succeeds()
    {
        var project = Project();
        project.Submit(Now);
        project.Approve(Actor, Now);
        Load(project);

        var result = await Handler().Handle(new ChangeProjectStatusCommand(project.Id, "Cancelled", null), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(ProjectStatus.Cancelled, project.Status);
        Assert.Null(project.CancellationReason);
    }

    [Fact]
    public async Task Draft_Target_ReturnsInvalid()
    {
        var project = Project();
        Load(project);

        var result = await Handler().Handle(new ChangeProjectStatusCommand(project.Id, "Draft", null), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Equal(ProjectStatus.Draft, project.Status);
    }

    [Fact]
    public async Task IllegalMove_ThrowsBusinessRuleViolation()
    {
        var project = Project(); // Draft — cannot go straight to InProgress
        Load(project);

        await Assert.ThrowsAsync<BusinessRuleViolationException>(() =>
            Handler().Handle(new ChangeProjectStatusCommand(project.Id, "InProgress", null), CancellationToken.None).AsTask());
    }
}
