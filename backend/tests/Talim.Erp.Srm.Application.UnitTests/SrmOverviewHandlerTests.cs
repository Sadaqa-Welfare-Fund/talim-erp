using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Campaigns.Queries.GetCampaignStatistics;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Features.Overview.Queries.GetSrmOverview;
using Talim.Erp.Srm.Application.Features.Projects.Queries.GetProjectStatistics;
using Talim.Erp.Srm.Application.Features.Tasks.Queries.GetTaskStatistics;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The composite handler's two jobs: dispatch exactly the modules it was given, and read the clock once so the
/// two clock-dependent members agree with each other and with what is published.
/// </summary>
public class SrmOverviewHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 1, 14, 32, 7, TimeSpan.Zero);

    private readonly Mock<IMediator> _mediator = new();

    private GetSrmOverviewQueryHandler Handler()
    {
        _mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<CampaignStatisticsDto>>>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.FromResult(Result<CampaignStatisticsDto>.Success(new CampaignStatisticsDto(1, []))));
        _mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<ProjectStatisticsDto>>>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.FromResult(Result<ProjectStatisticsDto>.Success(
                new ProjectStatisticsDto(Now, 1, 0, 0, 0, 0, [], [], [], []))));
        _mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<TaskStatisticsDto>>>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.FromResult(Result<TaskStatisticsDto>.Success(
                new TaskStatisticsDto(Now, 1, 0, 0, [], [], [], [], []))));

        return new GetSrmOverviewQueryHandler(_mediator.Object, new FakeTimeProvider(Now));
    }

    [Fact]
    public async Task Only_the_given_modules_are_dispatched()
    {
        var handler = Handler();

        var result = await handler.Handle(
            new GetSrmOverviewQuery([SrmModule.Campaigns]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value.Campaigns);
        Assert.Null(result.Value.Partners);

        // Never asked, not asked and discarded — with roughly forty round-trips behind a full sweep, that is the
        // whole value of the selector.
        _mediator.Verify(
            m => m.Send(It.IsAny<IRequest<Result<PartnerStatisticsDto>>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Both_clock_dependent_modules_receive_the_same_instant()
    {
        DateTimeOffset? projectInstant = null;
        DateTimeOffset? taskInstant = null;

        _mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<ProjectStatisticsDto>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<ProjectStatisticsDto>>, CancellationToken>(
                (q, _) => projectInstant = ((GetProjectStatisticsQuery)q).AsOf)
            .Returns(ValueTask.FromResult(Result<ProjectStatisticsDto>.Success(
                new ProjectStatisticsDto(Now, 1, 0, 0, 0, 0, [], [], [], []))));
        _mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<TaskStatisticsDto>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<TaskStatisticsDto>>, CancellationToken>(
                (q, _) => taskInstant = ((GetTaskStatisticsQuery)q).AsOf)
            .Returns(ValueTask.FromResult(Result<TaskStatisticsDto>.Success(
                new TaskStatisticsDto(Now, 1, 0, 0, [], [], [], [], []))));

        var handler = new GetSrmOverviewQueryHandler(_mediator.Object, new FakeTimeProvider(Now));

        var result = await handler.Handle(
            new GetSrmOverviewQuery([SrmModule.Projects, SrmModule.Tasks]), CancellationToken.None);

        // One clock read, handed to both: `delayed` and `overdue` in one payload describe the same moment, and it
        // is the moment published. Letting each read its own would differ by microseconds and leave neither
        // reproducible from the response.
        Assert.Equal(Now, projectInstant);
        Assert.Equal(Now, taskInstant);
        Assert.Equal(Now, result.Value.GeneratedAt);
    }

    [Fact]
    public async Task An_empty_selection_still_carries_the_instant()
    {
        var handler = Handler();

        var result = await handler.Handle(new GetSrmOverviewQuery([]), CancellationToken.None);

        Assert.Equal(Now, result.Value.GeneratedAt);
        Assert.Null(result.Value.Campaigns);
        _mediator.Verify(
            m => m.Send(It.IsAny<IRequest<Result<CampaignStatisticsDto>>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
