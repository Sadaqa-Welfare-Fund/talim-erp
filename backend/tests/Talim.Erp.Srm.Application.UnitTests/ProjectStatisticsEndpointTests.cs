using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Api.Endpoints.Projects;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// What the project statistics endpoint does with a request — which is, deliberately, to read nothing off it.
/// Drives the real endpoint through <c>Factory.Create</c> with a real query string; no server, no HTTP.
/// </summary>
public class ProjectStatisticsEndpointTests
{
    private static readonly DateTimeOffset GeneratedAt = new(2026, 8, 1, 14, 32, 7, TimeSpan.Zero);

    private static readonly ProjectStatisticsDto Statistics = new(
        GeneratedAt: GeneratedAt,
        Total: 120,
        Paused: 8,
        Delayed: 11,
        Beneficiaries: 45000,
        TargetQuantity: 8200,
        ByStatus: [new("Draft", "Draft", 20), new("InProgress", "In Progress", 100)],
        ByPriority: [new("High", "High", 120)],
        ByType: [new("11111111-1111-1111-1111-111111111111", "Relief", 120)],
        ByCountry: [new("33333333-3333-3333-3333-333333333333", "Kenya", 120)]);

    private static Mock<IMediator> Mediator()
    {
        var mock = new Mock<IMediator>();
        mock
            .Setup(m => m.Send(
                It.IsAny<IRequest<Result<ProjectStatisticsDto>>>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.FromResult(Result<ProjectStatisticsDto>.Success(Statistics)));
        return mock;
    }

    private static GetProjectStatisticsEndpoint Endpoint(string queryString, Mock<IMediator> mediator) =>
        Factory.Create<GetProjectStatisticsEndpoint>(
            ctx => ctx.Request.QueryString = new QueryString(queryString), mediator.Object);

    [Fact]
    public async Task A_bare_request_returns_every_member_of_the_response()
    {
        var result = await Endpoint("", Mediator()).ExecuteAsync(CancellationToken.None);

        var ok = Assert.IsType<Ok<ProjectStatisticsResponse>>(result.Result);
        Assert.NotNull(ok.Value);
        Assert.Equal(120, ok.Value.Total);
        Assert.Equal(8, ok.Value.Paused);
        Assert.Equal(11, ok.Value.Delayed);
        Assert.Equal(45000, ok.Value.Beneficiaries);
        Assert.Equal(8200, ok.Value.TargetQuantity);
        Assert.Equal(["Draft", "InProgress"], ok.Value.ByStatus.Select(b => b.Id));
        Assert.Equal("Kenya", Assert.Single(ok.Value.ByCountry).Name);
    }

    [Fact]
    public async Task Filter_and_paging_parameters_are_ignored_not_rejected()
    {
        var withParameters = await Endpoint(
                "?search=shelter&status=InProgress&priority=High&campaignIds=" + Guid.NewGuid()
                + "&from=2026-01-01&to=2026-12-31&pageNumber=3&pageSize=50",
                Mediator())
            .ExecuteAsync(CancellationToken.None);

        var bare = await Endpoint("", Mediator()).ExecuteAsync(CancellationToken.None);

        var withParametersOk = Assert.IsType<Ok<ProjectStatisticsResponse>>(withParameters.Result);
        var bareOk = Assert.IsType<Ok<ProjectStatisticsResponse>>(bare.Result);
        Assert.NotNull(withParametersOk.Value);
        Assert.NotNull(bareOk.Value);

        // Member by member: the response is a record, but its lists compare by reference, so record equality
        // would fail here for two responses that are in fact identical.
        Assert.Equal(bareOk.Value.Total, withParametersOk.Value.Total);
        Assert.Equal(bareOk.Value.Delayed, withParametersOk.Value.Delayed);
        Assert.Equal(bareOk.Value.ByStatus, withParametersOk.Value.ByStatus);
    }

    [Fact]
    public void The_route_is_a_literal_sibling_of_the_list_and_cannot_be_read_as_an_id()
    {
        Assert.Equal($"{ProjectApiRoutes.Base}/statistics", ProjectApiRoutes.Statistics);
        Assert.DoesNotContain("{", ProjectApiRoutes.Statistics, StringComparison.Ordinal);

        Assert.Contains("{id:guid}", ProjectApiRoutes.Get, StringComparison.Ordinal);
        Assert.Contains("{id:guid}", ProjectApiRoutes.Update, StringComparison.Ordinal);
        Assert.Contains("{id:guid}", ProjectApiRoutes.ChangeStatus, StringComparison.Ordinal);
        Assert.Contains("{id:guid}", ProjectApiRoutes.Pause, StringComparison.Ordinal);
        Assert.Contains("{id:guid}", ProjectApiRoutes.Activity, StringComparison.Ordinal);
    }
}
