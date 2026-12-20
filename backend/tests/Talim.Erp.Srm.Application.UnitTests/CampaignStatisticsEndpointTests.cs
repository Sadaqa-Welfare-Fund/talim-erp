using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Api.Endpoints.Campaigns;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// What the statistics endpoint does with a request — which is, deliberately, to read nothing off it. Drives the
/// real endpoint through <c>Factory.Create</c> with a real query string; no server, no HTTP.
/// </summary>
public class CampaignStatisticsEndpointTests
{
    private static readonly CampaignStatisticsDto Statistics = new(
        42, [new("Draft", "Draft", 15), new("Archived", "Archived", 27)]);

    private static GetCampaignStatisticsEndpoint Endpoint(string queryString, Mock<IMediator> mediator) =>
        Factory.Create<GetCampaignStatisticsEndpoint>(
            ctx => ctx.Request.QueryString = new QueryString(queryString), mediator.Object);

    private static Mock<IMediator> Mediator()
    {
        var mock = new Mock<IMediator>();
        mock
            .Setup(m => m.Send(
                It.IsAny<IRequest<Result<CampaignStatisticsDto>>>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.FromResult(Result<CampaignStatisticsDto>.Success(Statistics)));
        return mock;
    }

    [Fact]
    public async Task A_bare_request_returns_the_statistics_response()
    {
        var result = await Endpoint("", Mediator()).ExecuteAsync(CancellationToken.None);

        var ok = Assert.IsType<Ok<CampaignStatisticsResponse>>(result.Result);
        Assert.NotNull(ok.Value);
        Assert.Equal(42, ok.Value.Total);
        Assert.Equal(["Draft", "Archived"], ok.Value.ByStatus.Select(b => b.Id));
    }

    [Fact]
    public async Task Filter_and_paging_parameters_are_ignored_not_rejected()
    {
        // A client reusing the list's filter object will send these. They are not an error, and they change
        // nothing: statistics describe the module's whole set.
        var withParameters = await Endpoint(
                "?search=winter&status=Active&includeArchived=true&campaignTypeIds="
                + Guid.NewGuid() + "&from=2026-04-01&to=2026-05-01&pageNumber=3&pageSize=50",
                Mediator())
            .ExecuteAsync(CancellationToken.None);

        var bare = await Endpoint("", Mediator()).ExecuteAsync(CancellationToken.None);

        var withParametersOk = Assert.IsType<Ok<CampaignStatisticsResponse>>(withParameters.Result);
        var bareOk = Assert.IsType<Ok<CampaignStatisticsResponse>>(bare.Result);
        Assert.NotNull(withParametersOk.Value);
        Assert.NotNull(bareOk.Value);

        // Compared member by member: the response is a record, but its ByStatus list compares by reference, so
        // record equality would fail here for two responses that are in fact identical.
        Assert.Equal(bareOk.Value.Total, withParametersOk.Value.Total);
        Assert.Equal(bareOk.Value.ByStatus, withParametersOk.Value.ByStatus);
    }

    [Fact]
    public async Task A_malformed_date_is_ignored_too()
    {
        // There is no date filter to malform. What would have been a validation problem when statistics took a
        // window is now simply an unread parameter.
        var result = await Endpoint("?from=garbage", Mediator()).ExecuteAsync(CancellationToken.None);

        Assert.IsType<Ok<CampaignStatisticsResponse>>(result.Result);
    }

    [Fact]
    public async Task The_query_it_sends_carries_nothing()
    {
        GetCampaignStatisticsQueryCapture capture = new();
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(
                It.IsAny<IRequest<Result<CampaignStatisticsDto>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<CampaignStatisticsDto>>, CancellationToken>((q, _) => capture.Query = q)
            .Returns(ValueTask.FromResult(Result<CampaignStatisticsDto>.Success(Statistics)));

        await Endpoint("?search=winter", mediator).ExecuteAsync(CancellationToken.None);

        // The query type is parameterless, so equality with a fresh instance is the whole assertion: nothing
        // from the request could have reached it.
        Assert.Equal(
            new Application.Features.Campaigns.Queries.GetCampaignStatistics.GetCampaignStatisticsQuery(),
            capture.Query);
    }

    [Fact]
    public void The_route_is_a_literal_sibling_of_the_list_and_cannot_be_read_as_an_id()
    {
        Assert.Equal($"{CampaignApiRoutes.Base}/statistics", CampaignApiRoutes.Statistics);
        Assert.DoesNotContain("{", CampaignApiRoutes.Statistics, StringComparison.Ordinal);

        // The id templates constrain their segment, so `statistics` cannot match one of them even if ASP.NET's
        // literal-over-parameter precedence ever changed.
        Assert.Contains("{id:guid}", CampaignApiRoutes.Get, StringComparison.Ordinal);
        Assert.Contains("{id:guid}", CampaignApiRoutes.Update, StringComparison.Ordinal);
        Assert.Contains("{id:guid}", CampaignApiRoutes.ChangeStatus, StringComparison.Ordinal);
        Assert.Contains("{id:guid}", CampaignApiRoutes.Activity, StringComparison.Ordinal);
    }

    private sealed class GetCampaignStatisticsQueryCapture
    {
        public IRequest<Result<CampaignStatisticsDto>>? Query { get; set; }
    }
}
