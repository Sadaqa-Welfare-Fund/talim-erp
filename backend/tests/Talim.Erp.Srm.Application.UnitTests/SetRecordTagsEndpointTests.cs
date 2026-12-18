using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.Srm.Api.Endpoints.Campaigns;
using Talim.Erp.Srm.Api.Endpoints.Partners;
using Talim.Erp.Srm.Api.Endpoints.Projects;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Campaigns.Commands.SetCampaignTags;
using Talim.Erp.Srm.Application.Features.Partners.Commands.SetPartnerTags;
using Talim.Erp.Srm.Application.Features.Projects.Commands.SetProjectTags;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The tags-only endpoints of project, campaign and partner copy the route id and the wire tag set into the
/// command. One that dropped the tags would answer 200 and clear every tag the record carries.
/// </summary>
public class SetRecordTagsEndpointTests
{
    private static readonly Guid A = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid B = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static Mock<IMediator> Capturing<TDto>(Action<object> capture)
    {
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<TDto>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<TDto>>, CancellationToken>((c, _) => capture(c))
            .Returns(ValueTask.FromResult(Result<TDto>.NotFound()));
        return mediator;
    }

    [Fact]
    public async Task Project_forwards_the_route_id_and_the_tags()
    {
        var id = Guid.NewGuid();
        SetProjectTagsCommand? captured = null;
        var mediator = Capturing<ProjectDto>(c => captured = (SetProjectTagsCommand)c);

        var ep = Factory.Create<SetProjectTagsEndpoint>(
            ctx => ctx.Request.RouteValues["id"] = id.ToString(), mediator.Object);
        await ep.ExecuteAsync(new SetProjectTagsRequest([A, B]), CancellationToken.None);

        Assert.Equal(id, captured!.Id);
        Assert.Equal(new[] { A, B }, captured.TagIds);
    }

    [Fact]
    public async Task Campaign_forwards_the_route_id_and_the_tags()
    {
        var id = Guid.NewGuid();
        SetCampaignTagsCommand? captured = null;
        var mediator = Capturing<CampaignDto>(c => captured = (SetCampaignTagsCommand)c);

        var ep = Factory.Create<SetCampaignTagsEndpoint>(
            ctx => ctx.Request.RouteValues["id"] = id.ToString(), mediator.Object);
        await ep.ExecuteAsync(new SetCampaignTagsRequest([A, B]), CancellationToken.None);

        Assert.Equal(id, captured!.Id);
        Assert.Equal(new[] { A, B }, captured.TagIds);
    }

    [Fact]
    public async Task Partner_forwards_the_route_id_and_the_tags()
    {
        var id = Guid.NewGuid();
        SetPartnerTagsCommand? captured = null;
        var mediator = Capturing<PartnerDto>(c => captured = (SetPartnerTagsCommand)c);

        var ep = Factory.Create<SetPartnerTagsEndpoint>(
            ctx => ctx.Request.RouteValues["id"] = id.ToString(), mediator.Object);
        await ep.ExecuteAsync(new SetPartnerTagsRequest([A, B]), CancellationToken.None);

        Assert.Equal(id, captured!.Id);
        Assert.Equal(new[] { A, B }, captured.TagIds);
    }

    [Fact]
    public void Each_route_is_a_guid_constrained_tags_child_of_its_record()
    {
        Assert.Equal($"{ProjectApiRoutes.Base}/{{id:guid}}/tags", ProjectApiRoutes.SetTags);
        Assert.Equal($"{CampaignApiRoutes.Base}/{{id:guid}}/tags", CampaignApiRoutes.SetTags);
        Assert.Equal($"{PartnerApiRoutes.Base}/{{id:guid}}/tags", PartnerApiRoutes.SetTags);
    }
}
