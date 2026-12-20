using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Me.Queries.GetMeCampaignOverview;
using Talim.Erp.Srm.Application.Features.Me.Queries.GetMeOverview;
using Talim.Erp.Srm.Application.Features.Me.Queries.GetMeTaskOverview;
using Talim.Erp.Srm.Application.Features.Me.Queries.GetMeProjectOverview;

namespace Talim.Erp.Srm.Application.UnitTests;

public class MeOverviewHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 14, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Me = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private static readonly MeTaskOverviewDto Tasks = new(4, 1, 2, 1, [], []);
    private static readonly MeProjectOverviewDto Projects = new(6, 4, 2, 1, []);
    private static readonly MeCampaignOverviewDto Campaigns = new(6, 4, 2, 1, []);

    private static Mock<ICurrentUserContext> User(Guid? id)
    {
        var mock = new Mock<ICurrentUserContext>();
        mock.SetupGet(u => u.LocalUserId).Returns(id);
        return mock;
    }

    private static Mock<IMediator> SubQueries()
    {
        var mock = new Mock<IMediator>();
        mock.Setup(m => m.Send(It.IsAny<GetMeTaskOverviewQuery>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.FromResult(Result<MeTaskOverviewDto>.Success(Tasks)));
        mock.Setup(m => m.Send(It.IsAny<GetMeProjectOverviewQuery>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.FromResult(Result<MeProjectOverviewDto>.Success(Projects)));
        mock.Setup(m => m.Send(It.IsAny<GetMeCampaignOverviewQuery>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.FromResult(Result<MeCampaignOverviewDto>.Success(Campaigns)));
        return mock;
    }

    [Fact]
    public async Task Composes_both_sections_against_one_instant()
    {
        var mediator = SubQueries();
        var handler = new GetMeOverviewQueryHandler(
            mediator.Object, new FakeTimeProvider(Now), User(Me).Object);

        var result = await handler.Handle(new GetMeOverviewQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(Now, result.Value.GeneratedAt);
        Assert.Equal(4, result.Value.Tasks.Open);
        Assert.Equal(6, result.Value.Projects.Total);
        Assert.Equal(6, result.Value.Campaigns.Total);

        // All sub-queries carried the same instant and a +7d window.
        mediator.Verify(m => m.Send(
            It.Is<GetMeTaskOverviewQuery>(q =>
                q.UserId == Me && q.NowUtc == Now && q.DueSoonUntil == Now.AddDays(7) && q.DueSoonTake == 5),
            It.IsAny<CancellationToken>()), Times.Once);
        mediator.Verify(m => m.Send(
            It.Is<GetMeProjectOverviewQuery>(q =>
                q.UserId == Me && q.NowUtc == Now && q.DueSoonUntil == Now.AddDays(7) && q.DueSoonTake == 5),
            It.IsAny<CancellationToken>()), Times.Once);
        mediator.Verify(m => m.Send(
            It.Is<GetMeCampaignOverviewQuery>(q =>
                q.UserId == Me && q.NowUtc == Now && q.DueSoonUntil == Now.AddDays(7) && q.DueSoonTake == 5),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Unprovisioned_user_gets_an_empty_dashboard()
    {
        var mediator = SubQueries();
        var handler = new GetMeOverviewQueryHandler(
            mediator.Object, new FakeTimeProvider(Now), User(null).Object);

        var result = await handler.Handle(new GetMeOverviewQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, result.Value.Tasks.Open);
        Assert.Empty(result.Value.Tasks.DueSoon);
        Assert.Equal(0, result.Value.Projects.Total);
        Assert.Empty(result.Value.Projects.DueSoon);
        Assert.Equal(0, result.Value.Campaigns.Total);
        Assert.Empty(result.Value.Campaigns.DueSoon);
        mediator.Verify(m => m.Send(It.IsAny<IRequest<Result<MeTaskOverviewDto>>>(), It.IsAny<CancellationToken>()),
            Times.Never);
        mediator.Verify(
            m => m.Send(It.IsAny<GetMeCampaignOverviewQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>A clock pinned to one instant, as the project and task handler tests keep their own.</summary>
    private sealed class FakeTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
