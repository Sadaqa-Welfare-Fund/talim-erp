using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Api.Endpoints.Tasks;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// What the task statistics endpoint does with a request — which is, deliberately, to read nothing off it.
/// Drives the real endpoint through <c>Factory.Create</c> with a real query string; no server, no HTTP.
/// </summary>
public class TaskStatisticsEndpointTests
{
    private static readonly DateTimeOffset GeneratedAt = new(2026, 8, 1, 14, 32, 7, TimeSpan.Zero);

    private static readonly TaskStatisticsDto Statistics = new(
        GeneratedAt: GeneratedAt,
        Total: 480,
        Blocked: 22,
        Overdue: 65,
        ByStatus: [new("Pending", "Pending", 200), new("InProgress", "In Progress", 280)],
        ByPriority: [new("Medium", "Medium", 480)],
        ByType: [new("11111111-1111-1111-1111-111111111111", "Call", 480)],
        ByOwnerKind:
        [
            new("Partner", "Partner", 300),
            new("Campaign", "Campaign", 80),
            new("Project", "Project", 100),
            new("Contact", "Contact", 0),
        ],
        WithTag: [new("33333333-3333-3333-3333-333333333333", "Urgent", 95)]);

    private static Mock<IMediator> Mediator()
    {
        var mock = new Mock<IMediator>();
        mock
            .Setup(m => m.Send(
                It.IsAny<IRequest<Result<TaskStatisticsDto>>>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.FromResult(Result<TaskStatisticsDto>.Success(Statistics)));
        return mock;
    }

    private static GetTaskStatisticsEndpoint Endpoint(string queryString, Mock<IMediator> mediator) =>
        Factory.Create<GetTaskStatisticsEndpoint>(
            ctx => ctx.Request.QueryString = new QueryString(queryString), mediator.Object);

    [Fact]
    public async Task A_bare_request_returns_every_member_of_the_response()
    {
        var result = await Endpoint("", Mediator()).ExecuteAsync(CancellationToken.None);

        var ok = Assert.IsType<Ok<TaskStatisticsResponse>>(result.Result);
        Assert.NotNull(ok.Value);
        Assert.Equal(480, ok.Value.Total);
        Assert.Equal(22, ok.Value.Blocked);
        Assert.Equal(65, ok.Value.Overdue);
        Assert.Equal(["Pending", "InProgress"], ok.Value.ByStatus.Select(b => b.Id));
        Assert.Equal(["Partner", "Campaign", "Project", "Contact"], ok.Value.ByOwnerKind.Select(b => b.Id));
        Assert.Equal("Urgent", Assert.Single(ok.Value.WithTag).Name);
    }

    [Fact]
    public async Task Filter_and_paging_parameters_are_ignored_not_rejected()
    {
        // The task list has fifteen filters, including overdueOnly and assignee — none of them reach here.
        var withParameters = await Endpoint(
                "?search=call&status=Pending&priority=High&blocked=true&overdueOnly=true"
                + "&assigneeUserIds=" + Guid.NewGuid() + "&pageNumber=3&pageSize=50",
                Mediator())
            .ExecuteAsync(CancellationToken.None);

        var bare = await Endpoint("", Mediator()).ExecuteAsync(CancellationToken.None);

        var withParametersOk = Assert.IsType<Ok<TaskStatisticsResponse>>(withParameters.Result);
        var bareOk = Assert.IsType<Ok<TaskStatisticsResponse>>(bare.Result);
        Assert.NotNull(withParametersOk.Value);
        Assert.NotNull(bareOk.Value);

        // Member by member: the response is a record, but its lists compare by reference, so record equality
        // would fail here for two responses that are in fact identical.
        Assert.Equal(bareOk.Value.Total, withParametersOk.Value.Total);
        Assert.Equal(bareOk.Value.Overdue, withParametersOk.Value.Overdue);
        Assert.Equal(bareOk.Value.ByOwnerKind, withParametersOk.Value.ByOwnerKind);
    }

    [Fact]
    public void The_route_is_a_literal_sibling_of_the_list_and_cannot_be_read_as_an_id()
    {
        Assert.Equal($"{TaskApiRoutes.Base}/statistics", TaskApiRoutes.Statistics);
        Assert.DoesNotContain("{", TaskApiRoutes.Statistics, StringComparison.Ordinal);

        Assert.Contains("{id:guid}", TaskApiRoutes.Get, StringComparison.Ordinal);
        Assert.Contains("{id:guid}", TaskApiRoutes.Update, StringComparison.Ordinal);
        Assert.Contains("{id:guid}", TaskApiRoutes.ChangeStatus, StringComparison.Ordinal);
        Assert.Contains("{id:guid}", TaskApiRoutes.Block, StringComparison.Ordinal);
        Assert.Contains("{id:guid}", TaskApiRoutes.Activity, StringComparison.Ordinal);
    }
}
