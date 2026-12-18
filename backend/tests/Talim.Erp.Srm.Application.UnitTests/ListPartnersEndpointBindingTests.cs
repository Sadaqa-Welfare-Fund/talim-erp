using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Api.Endpoints.Partners;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Partners.Queries.ListPartners;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// Pins how the catalogue filters arrive off the wire. These are the repo's first array-valued query
/// parameters, so the binder's behaviour is something we depend on rather than something we chose — and a test
/// on <c>ListPartnersQuery</c> alone would prove nothing about it, because the query record is what the binder
/// produces, not what it consumes.
/// <para>
/// Drives the real endpoint through <c>Factory.Create</c> with a real query string and captures the query it
/// sends. No server, no HTTP.
/// </para>
/// </summary>
public class ListPartnersEndpointBindingTests
{
    private static readonly Guid A = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid B = Guid.Parse("22222222-2222-2222-2222-222222222222");

    /// <summary>Runs the endpoint against a query string and returns the query it handed to the mediator.</summary>
    private static async Task<ListPartnersQuery> BindAsync(string queryString)
    {
        ListPartnersQuery? captured = null;
        var mediator = new Mock<IMediator>();
        // Send resolves to the IRequest<T> overload, so the callback has to be typed to that — capture and
        // downcast rather than fight the generic dispatch.
        mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<PaginationResult<PartnerListItemDto>>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<PaginationResult<PartnerListItemDto>>>, CancellationToken>(
                (q, _) => captured = (ListPartnersQuery)q)
            .Returns(ValueTask.FromResult(Result<PaginationResult<PartnerListItemDto>>.Success(
                new PaginationResult<PartnerListItemDto>([], 0, 1, 20))));

        var ep = Factory.Create<ListPartnersEndpoint>(
            ctx => ctx.Request.QueryString = new QueryString(queryString),
            mediator.Object);

        await ep.ExecuteAsync(CancellationToken.None);

        Assert.NotNull(captured);
        return captured;
    }

    [Fact]
    public async Task TagIds_BindLikeTheCatalogueFilters()
    {
        var query = await BindAsync($"?tagIds={A}&tagIds={B}");

        Assert.Equal(new[] { A, B }, query.TagIds);
    }

    [Fact]
    public async Task RepeatedKeys_BindAsSeparateIds()
    {
        var query = await BindAsync($"?countryIds={A}&countryIds={B}");

        Assert.Equal(new[] { A, B }, query.CountryIds);
    }

    [Fact]
    public async Task CommaSeparated_BindsAsSeparateIds()
    {
        var query = await BindAsync($"?countryIds={A},{B}");

        Assert.Equal(new[] { A, B }, query.CountryIds);
    }

    [Fact]
    public async Task SingleValue_BindsAsOneId()
    {
        var query = await BindAsync($"?countryIds={A}");

        Assert.Equal(new[] { A }, query.CountryIds);
    }

    [Fact]
    public async Task AbsentFilters_BindToNull()
    {
        var query = await BindAsync("?pageNumber=1");

        Assert.Null(query.CountryIds);
        Assert.Null(query.LanguageIds);
        Assert.Null(query.ServedProgramAreaIds);
        Assert.Null(query.JudgedProgramAreaIds);
        Assert.Null(query.RedFlagIds);
        Assert.Null(query.PartnerTypeIds);
    }

    /// <summary>Every filter is wired to its own query key — a copy/paste slip binding two names to one
    /// parameter is exactly the bug this catches.</summary>
    [Fact]
    public async Task EveryFilter_BindsFromItsOwnKey()
    {
        var query = await BindAsync(
            $"?countryIds={A}&languageIds={B}&servedProgramAreaIds={A}&judgedProgramAreaIds={B}" +
            $"&redFlagIds={A}&partnerTypeIds={B}");

        Assert.Equal(new[] { A }, query.CountryIds);
        Assert.Equal(new[] { B }, query.LanguageIds);
        Assert.Equal(new[] { A }, query.ServedProgramAreaIds);
        Assert.Equal(new[] { B }, query.JudgedProgramAreaIds);
        Assert.Equal(new[] { A }, query.RedFlagIds);
        Assert.Equal(new[] { B }, query.PartnerTypeIds);
    }

    [Fact]
    public async Task CatalogueFilters_CombineWithTheScalarOnes()
    {
        var query = await BindAsync($"?search=acme&status=Active&riskLevel=High&mouSigned=true&approvedForNewProjects=true&countryIds={A}");

        Assert.Equal("acme", query.Search);
        Assert.Equal("Active", query.Status);
        Assert.Equal("High", query.RiskLevel);
        Assert.True(query.MouSigned);
        Assert.True(query.ApprovedForNewProjects);
        Assert.Equal(new[] { A }, query.CountryIds);
    }

    /// <summary>`Guid.Empty` binds as a legitimate Guid — the binder has no opinion on it. Dropping it is the
    /// spec's job (an empty id is not a reference), which is why this is worth pinning: the filter cannot rely
    /// on the binder to keep it out.</summary>
    [Fact]
    public async Task EmptyGuid_Binds_AndIsNotRejectedByTheBinder()
    {
        var query = await BindAsync($"?countryIds={Guid.Empty}");

        Assert.Equal(new[] { Guid.Empty }, query.CountryIds);
    }
}
