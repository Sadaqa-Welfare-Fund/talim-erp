using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.Srm.Api.Endpoints.Partners;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Partners.Commands.CreatePartner;
using Talim.Erp.Srm.Application.Features.Partners.Commands.UpdatePartner;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// Both partner writes copy the wire field into the command. An endpoint that dropped it would answer 200 and —
/// on the full-replace update — clear every tag the partner carries. The list binding is pinned separately in
/// <see cref="ListPartnersEndpointBindingTests"/>.
/// </summary>
public class PartnerTagsEndpointTests
{
    private static readonly Guid A = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid B = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task Create_forwards_the_tags()
    {
        CreatePartnerCommand? captured = null;
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<PartnerDto>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<PartnerDto>>, CancellationToken>((c, _) => captured = (CreatePartnerCommand)c)
            .Returns(ValueTask.FromResult(Result<PartnerDto>.Invalid(new ValidationError())));

        var ep = Factory.Create<CreatePartnerEndpoint>(mediator.Object);
        await ep.ExecuteAsync(new CreatePartnerRequest("Crescent Relief", TagIds: [A, B]), CancellationToken.None);

        Assert.Equal(new[] { A, B }, captured!.TagIds);
    }

    [Fact]
    public async Task Update_forwards_the_tags()
    {
        UpdatePartnerCommand? captured = null;
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<PartnerDto>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<PartnerDto>>, CancellationToken>((c, _) => captured = (UpdatePartnerCommand)c)
            .Returns(ValueTask.FromResult(Result<PartnerDto>.NotFound()));

        var ep = Factory.Create<UpdatePartnerEndpoint>(
            ctx => ctx.Request.RouteValues["id"] = Guid.NewGuid().ToString(), mediator.Object);
        await ep.ExecuteAsync(new UpdatePartnerRequest("Crescent Relief", TagIds: [A]), CancellationToken.None);

        Assert.Equal(new[] { A }, captured!.TagIds);
    }
}
