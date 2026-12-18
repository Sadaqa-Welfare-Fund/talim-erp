using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Api.Endpoints.Me;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.UnitTests;

public class MeOverviewEndpointTests
{
    private static readonly DateTimeOffset GeneratedAt = new(2026, 8, 14, 9, 0, 0, TimeSpan.Zero);

    private static readonly MeOverviewDto Overview = new(
        GeneratedAt,
        new MeTaskOverviewDto(4, 1, 2, 1,
            [new MeTaskDueSoonDto(
                Guid.Parse("11111111-1111-1111-1111-111111111111"),
                "Call partner", GeneratedAt.AddDays(2), "High", "Pending")],
            [new MeTaskDueSoonDto(
                Guid.Parse("44444444-4444-4444-4444-444444444444"),
                "Send report", GeneratedAt.AddDays(-3), "Urgent", "Overdue")]),
        new MeProjectOverviewDto(6, 4, 2, 1,
            [new MeProjectDueSoonDto(
                Guid.Parse("22222222-2222-2222-2222-222222222222"),
                "Water wells", GeneratedAt.AddDays(5), "InProgress")]),
        new MeCampaignOverviewDto(6, 4, 2, 1,
            [new MeCampaignDueSoonDto(
                Guid.Parse("33333333-3333-3333-3333-333333333333"),
                "Ramadan drive", GeneratedAt.AddDays(6), "Active")]));

    private static Mock<IMediator> Mediator()
    {
        var mock = new Mock<IMediator>();
        mock.Setup(m => m.Send(
                It.IsAny<IRequest<Result<MeOverviewDto>>>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.FromResult(Result<MeOverviewDto>.Success(Overview)));
        return mock;
    }

    [Fact]
    public async Task Returns_all_sections()
    {
        var endpoint = Factory.Create<GetMeOverviewEndpoint>(Mediator().Object);

        var result = await endpoint.ExecuteAsync(CancellationToken.None);

        var ok = Assert.IsType<Ok<MeOverviewResponse>>(result.Result);
        Assert.NotNull(ok.Value);
        Assert.Equal(GeneratedAt, ok.Value.GeneratedAt);
        Assert.Equal(4, ok.Value.Tasks.Open);
        Assert.Equal(6, ok.Value.Projects.Total);
        Assert.Equal(6, ok.Value.Campaigns.Total);
        Assert.Equal("Call partner", Assert.Single(ok.Value.Tasks.DueSoon).Title);
        Assert.Equal("Send report", Assert.Single(ok.Value.Tasks.OverdueItems).Title);
        Assert.Equal("Water wells", Assert.Single(ok.Value.Projects.DueSoon).Title);
        Assert.Equal("Ramadan drive", Assert.Single(ok.Value.Campaigns.DueSoon).Name);
    }
}
