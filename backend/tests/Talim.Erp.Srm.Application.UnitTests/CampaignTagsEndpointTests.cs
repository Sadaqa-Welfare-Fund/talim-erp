using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Api.Endpoints.Campaigns;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Campaigns.Commands.CreateCampaign;
using Talim.Erp.Srm.Application.Features.Campaigns.Commands.UpdateCampaign;
using Talim.Erp.Srm.Application.Features.Campaigns.Queries.ListCampaigns;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The three campaign endpoints hand the tags on: the list binds <c>tagIds</c> like its type filter, and both
/// writes copy the wire field into the command. An endpoint that dropped it would answer 200 and — on the
/// full-replace update — clear every tag the campaign carries.
/// </summary>
public class CampaignTagsEndpointTests
{
    private static readonly Guid A = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid B = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task List_binds_tagIds()
    {
        ListCampaignsQuery? captured = null;
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<PaginationResult<CampaignListItemDto>>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<PaginationResult<CampaignListItemDto>>>, CancellationToken>(
                (q, _) => captured = (ListCampaignsQuery)q)
            .Returns(ValueTask.FromResult(Result<PaginationResult<CampaignListItemDto>>.Success(
                new PaginationResult<CampaignListItemDto>([], 0, 1, 20))));

        var ep = Factory.Create<ListCampaignsEndpoint>(
            ctx => ctx.Request.QueryString = new QueryString($"?tagIds={A}&tagIds={B}"), mediator.Object);
        await ep.ExecuteAsync(CancellationToken.None);

        Assert.Equal(new[] { A, B }, captured!.TagIds);
    }

    [Fact]
    public async Task Create_forwards_the_tags()
    {
        CreateCampaignCommand? captured = null;
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<CampaignDto>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<CampaignDto>>, CancellationToken>((c, _) => captured = (CreateCampaignCommand)c)
            .Returns(ValueTask.FromResult(Result<CampaignDto>.Invalid(new ValidationError())));

        var ep = Factory.Create<CreateCampaignEndpoint>(mediator.Object);
        await ep.ExecuteAsync(new CreateCampaignRequest("Winter Appeal", TagIds: [A, B]), CancellationToken.None);

        Assert.Equal(new[] { A, B }, captured!.TagIds);
    }

    [Fact]
    public async Task Update_forwards_the_tags()
    {
        UpdateCampaignCommand? captured = null;
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<CampaignDto>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<CampaignDto>>, CancellationToken>((c, _) => captured = (UpdateCampaignCommand)c)
            .Returns(ValueTask.FromResult(Result<CampaignDto>.NotFound()));

        var ep = Factory.Create<UpdateCampaignEndpoint>(
            ctx => ctx.Request.RouteValues["id"] = Guid.NewGuid().ToString(), mediator.Object);
        await ep.ExecuteAsync(new UpdateCampaignRequest("Winter Appeal", TagIds: [A]), CancellationToken.None);

        Assert.Equal(new[] { A }, captured!.TagIds);
    }
}
