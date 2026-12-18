using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Api.Endpoints.Partners;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// What the partner statistics endpoint does with a request — which is, deliberately, to read nothing off it.
/// Drives the real endpoint through <c>Factory.Create</c> with a real query string; no server, no HTTP.
/// </summary>
public class PartnerStatisticsEndpointTests
{
    private static readonly PartnerStatisticsDto Statistics = new(
        Total: 100,
        Flagged: 7,
        MouSigned: 62,
        ApprovedForNewProjects: 48,
        ByStatus: [new("Draft", "Draft", 10), new("Active", "Active", 90)],
        ByRiskLevel: [new("Low", "Low", 100)],
        ByDueDiligenceStatus: [new("Approved", "Approved", 100)],
        ByType: [new("11111111-1111-1111-1111-111111111111", "NGO", 100)],
        WithRedFlag: [new("33333333-3333-3333-3333-333333333333", "Sanctions", 4)],
        WithOperatingCountry: [new("44444444-4444-4444-4444-444444444444", "Kenya", 28)]);

    private static Mock<IMediator> Mediator()
    {
        var mock = new Mock<IMediator>();
        mock
            .Setup(m => m.Send(
                It.IsAny<IRequest<Result<PartnerStatisticsDto>>>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.FromResult(Result<PartnerStatisticsDto>.Success(Statistics)));
        return mock;
    }

    private static GetPartnerStatisticsEndpoint Endpoint(string queryString, Mock<IMediator> mediator) =>
        Factory.Create<GetPartnerStatisticsEndpoint>(
            ctx => ctx.Request.QueryString = new QueryString(queryString), mediator.Object);

    [Fact]
    public async Task A_bare_request_returns_every_member_of_the_response()
    {
        var result = await Endpoint("", Mediator()).ExecuteAsync(CancellationToken.None);

        var ok = Assert.IsType<Ok<PartnerStatisticsResponse>>(result.Result);
        Assert.NotNull(ok.Value);
        Assert.Equal(100, ok.Value.Total);
        Assert.Equal(7, ok.Value.Flagged);
        Assert.Equal(62, ok.Value.MouSigned);
        Assert.Equal(48, ok.Value.ApprovedForNewProjects);
        Assert.Equal(["Draft", "Active"], ok.Value.ByStatus.Select(b => b.Id));
        Assert.Equal("Sanctions", Assert.Single(ok.Value.WithRedFlag).Name);
        Assert.Equal("Kenya", Assert.Single(ok.Value.WithOperatingCountry).Name);
    }

    [Fact]
    public async Task Filter_and_paging_parameters_are_ignored_not_rejected()
    {
        // The partners list has eleven filters; a header reusing its filter object sends them here too. None is
        // read, and none is an error.
        var withParameters = await Endpoint(
                "?search=acme&status=Active&riskLevel=High&mouSigned=true&approvedForNewProjects=false"
                + "&countryIds=" + Guid.NewGuid() + "&pageNumber=3&pageSize=50",
                Mediator())
            .ExecuteAsync(CancellationToken.None);

        var bare = await Endpoint("", Mediator()).ExecuteAsync(CancellationToken.None);

        var withParametersOk = Assert.IsType<Ok<PartnerStatisticsResponse>>(withParameters.Result);
        var bareOk = Assert.IsType<Ok<PartnerStatisticsResponse>>(bare.Result);
        Assert.NotNull(withParametersOk.Value);
        Assert.NotNull(bareOk.Value);

        // Member by member: the response is a record, but its lists compare by reference, so record equality
        // would fail here for two responses that are in fact identical.
        Assert.Equal(bareOk.Value.Total, withParametersOk.Value.Total);
        Assert.Equal(bareOk.Value.ByStatus, withParametersOk.Value.ByStatus);
        Assert.Equal(bareOk.Value.WithRedFlag, withParametersOk.Value.WithRedFlag);
    }

    [Fact]
    public void The_route_is_a_literal_sibling_of_the_list_and_cannot_be_read_as_an_id()
    {
        Assert.Equal($"{PartnerApiRoutes.Base}/statistics", PartnerApiRoutes.Statistics);
        Assert.DoesNotContain("{", PartnerApiRoutes.Statistics, StringComparison.Ordinal);

        Assert.Contains("{id:guid}", PartnerApiRoutes.Get, StringComparison.Ordinal);
        Assert.Contains("{id:guid}", PartnerApiRoutes.Update, StringComparison.Ordinal);
        Assert.Contains("{id:guid}", PartnerApiRoutes.ChangeStatus, StringComparison.Ordinal);
        Assert.Contains("{id:guid}", PartnerApiRoutes.Approval, StringComparison.Ordinal);
        Assert.Contains("{id:guid}", PartnerApiRoutes.Mou, StringComparison.Ordinal);
        Assert.Contains("{id:guid}", PartnerApiRoutes.Compliance, StringComparison.Ordinal);
        Assert.Contains("{id:guid}", PartnerApiRoutes.PrimaryContact, StringComparison.Ordinal);
        Assert.Contains("{id:guid}", PartnerApiRoutes.Activity, StringComparison.Ordinal);
    }
}
