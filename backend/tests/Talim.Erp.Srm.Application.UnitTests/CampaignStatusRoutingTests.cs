using Ardalis.Result;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Campaigns.Commands.ChangeCampaignStatus;
using Talim.Erp.Srm.Application.Features.Campaigns.Mappers;
using Talim.Erp.Srm.Domain.Campaigns.Enums;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using CampaignAggregate = Talim.Erp.Srm.Domain.Campaigns.Aggregates.Campaign;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The status endpoint routes a target status name to the aggregate's guarded transition. The load-bearing
/// cases are the ones where the target <c>Active</c> forks by current state (Restore from Archived, Reopen from
/// Completed, Activate otherwise) and the unreachable <c>Draft</c> target.
/// </summary>
public class CampaignStatusRoutingTests
{
    private static readonly CampaignPeriod Period =
        CampaignPeriod.Create(new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero));

    private readonly Mock<ICampaignRepository> _repository = new();
    private readonly Mock<ICampaignCatalogueNameResolver> _names = new();

    private ChangeCampaignStatusCommandHandler Handler()
    {
        _names.Setup(n => n.ResolveAsync(It.IsAny<CampaignAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(CampaignCatalogueNames.Empty);
        return new ChangeCampaignStatusCommandHandler(_repository.Object, _names.Object, TimeProvider.System);
    }

    private CampaignAggregate Given(CampaignStatus born, params Action<CampaignAggregate>[] moves)
    {
        var campaign = CampaignAggregate.Create("Winter Appeal", DateTimeOffset.UnixEpoch, Guid.NewGuid(), Period, born);
        foreach (var move in moves)
        {
            move(campaign);
        }

        _repository.Setup(r => r.GetWithTagsAsync(campaign.Id, It.IsAny<CancellationToken>())).ReturnsAsync(campaign);
        return campaign;
    }

    private async Task<Result<Application.DTOs.CampaignDto>> Change(CampaignAggregate campaign, string target) =>
        await Handler().Handle(new ChangeCampaignStatusCommand(campaign.Id, target), CancellationToken.None);

    [Fact]
    public async Task TargetActive_FromCompleted_Reopens()
    {
        var campaign = Given(CampaignStatus.Active, c => c.Complete(DateTimeOffset.UnixEpoch));

        var result = await Change(campaign, "Active");

        Assert.True(result.IsSuccess);
        Assert.Equal(CampaignStatus.Active, campaign.Status);
    }

    [Fact]
    public async Task TargetActive_FromArchived_Restores()
    {
        var campaign = Given(CampaignStatus.Active, c => c.Archive(DateTimeOffset.UnixEpoch));

        var result = await Change(campaign, "Active");

        Assert.True(result.IsSuccess);
        Assert.Equal(CampaignStatus.Active, campaign.Status);
    }

    [Fact]
    public async Task TargetActive_FromDraft_Activates()
    {
        var campaign = Given(CampaignStatus.Draft);

        await Change(campaign, "Active");

        Assert.Equal(CampaignStatus.Active, campaign.Status);
    }

    [Fact]
    public async Task TargetArchived_IsUnconditional()
    {
        var campaign = Given(CampaignStatus.Draft, c => c.Plan(DateTimeOffset.UnixEpoch));

        await Change(campaign, "Archived");

        Assert.Equal(CampaignStatus.Archived, campaign.Status);
    }

    [Fact]
    public async Task TargetDraft_IsRejectedAsInvalid()
    {
        var campaign = Given(CampaignStatus.Active);

        var result = await Change(campaign, "Draft");

        Assert.Equal(ResultStatus.Invalid, result.Status);
    }

    [Fact]
    public async Task IllegalTransition_SurfacesAsBusinessRuleViolation()
    {
        var campaign = Given(CampaignStatus.Draft);

        // Draft → Completed is illegal; the aggregate guard throws, the pipeline maps it (not caught here).
        await Assert.ThrowsAsync<Talim.Erp.SharedKernel.Exceptions.BusinessRuleViolationException>(
            () => Change(campaign, "Completed"));
    }

    [Fact]
    public async Task UnknownId_ReturnsNotFound()
    {
        _repository.Setup(r => r.GetWithTagsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((CampaignAggregate?)null);
        _names.Setup(n => n.ResolveAsync(It.IsAny<CampaignAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(CampaignCatalogueNames.Empty);

        var result = await new ChangeCampaignStatusCommandHandler(_repository.Object, _names.Object, TimeProvider.System)
            .Handle(new ChangeCampaignStatusCommand(Guid.NewGuid(), "Active"), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }
}
