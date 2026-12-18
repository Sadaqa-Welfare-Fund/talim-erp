using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Api.Endpoints.Contacts;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// What the contact statistics endpoint does with a request — which is, deliberately, to read nothing off it.
/// Drives the real endpoint through <c>Factory.Create</c> with a real query string; no server, no HTTP.
/// </summary>
public class ContactStatisticsEndpointTests
{
    private static readonly ContactStatisticsDto Statistics = new(
        Total: 340,
        Active: 312,
        LinkedToPartner: 280,
        PrimaryForPartner: 74,
        WhatsappReachable: 190,
        EmergencyContactOnFile: 45,
        ByContactType: [new("Primary", "Primary", 200), new("Finance", "Finance", 140)],
        ByPreferredChannel: [new("Email", "Email", 340)],
        ByCountry: [new("11111111-1111-1111-1111-111111111111", "Kenya", 340)],
        WithLanguage: [new("33333333-3333-3333-3333-333333333333", "Swahili", 95)]);

    private static Mock<IMediator> Mediator()
    {
        var mock = new Mock<IMediator>();
        mock
            .Setup(m => m.Send(
                It.IsAny<IRequest<Result<ContactStatisticsDto>>>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.FromResult(Result<ContactStatisticsDto>.Success(Statistics)));
        return mock;
    }

    private static GetContactStatisticsEndpoint Endpoint(string queryString, Mock<IMediator> mediator) =>
        Factory.Create<GetContactStatisticsEndpoint>(
            ctx => ctx.Request.QueryString = new QueryString(queryString), mediator.Object);

    [Fact]
    public async Task A_bare_request_returns_every_member_of_the_response()
    {
        var result = await Endpoint("", Mediator()).ExecuteAsync(CancellationToken.None);

        var ok = Assert.IsType<Ok<ContactStatisticsResponse>>(result.Result);
        Assert.NotNull(ok.Value);
        Assert.Equal(340, ok.Value.Total);
        Assert.Equal(312, ok.Value.Active);
        Assert.Equal(280, ok.Value.LinkedToPartner);
        Assert.Equal(74, ok.Value.PrimaryForPartner);
        Assert.Equal(190, ok.Value.WhatsappReachable);
        Assert.Equal(45, ok.Value.EmergencyContactOnFile);
        Assert.Equal(["Primary", "Finance"], ok.Value.ByContactType.Select(b => b.Id));
        Assert.Equal("Swahili", Assert.Single(ok.Value.WithLanguage).Name);
    }

    [Fact]
    public async Task Filter_and_paging_parameters_are_ignored_not_rejected()
    {
        var withParameters = await Endpoint(
                "?search=amina&isActive=true&contactType=Finance&partnerId=" + Guid.NewGuid()
                + "&countryIds=" + Guid.NewGuid() + "&pageNumber=3&pageSize=50",
                Mediator())
            .ExecuteAsync(CancellationToken.None);

        var bare = await Endpoint("", Mediator()).ExecuteAsync(CancellationToken.None);

        var withParametersOk = Assert.IsType<Ok<ContactStatisticsResponse>>(withParameters.Result);
        var bareOk = Assert.IsType<Ok<ContactStatisticsResponse>>(bare.Result);
        Assert.NotNull(withParametersOk.Value);
        Assert.NotNull(bareOk.Value);

        // Member by member: the response is a record, but its lists compare by reference, so record equality
        // would fail here for two responses that are in fact identical.
        Assert.Equal(bareOk.Value.Total, withParametersOk.Value.Total);
        Assert.Equal(bareOk.Value.Active, withParametersOk.Value.Active);
        Assert.Equal(bareOk.Value.ByContactType, withParametersOk.Value.ByContactType);
        Assert.Equal(bareOk.Value.WithLanguage, withParametersOk.Value.WithLanguage);
    }

    [Fact]
    public void The_route_is_a_literal_sibling_of_the_list_and_cannot_be_read_as_an_id()
    {
        Assert.Equal($"{ContactApiRoutes.Base}/statistics", ContactApiRoutes.Statistics);
        Assert.DoesNotContain("{", ContactApiRoutes.Statistics, StringComparison.Ordinal);

        Assert.Contains("{id:guid}", ContactApiRoutes.Get, StringComparison.Ordinal);
        Assert.Contains("{id:guid}", ContactApiRoutes.Update, StringComparison.Ordinal);
        Assert.Contains("{id:guid}", ContactApiRoutes.SetActive, StringComparison.Ordinal);
        Assert.Contains("{id:guid}", ContactApiRoutes.Activity, StringComparison.Ordinal);
    }
}
