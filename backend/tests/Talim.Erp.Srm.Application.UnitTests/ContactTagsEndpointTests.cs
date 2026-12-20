using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Api.Endpoints.Contacts;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Contacts.Commands.CreateContact;
using Talim.Erp.Srm.Application.Features.Contacts.Commands.SetContactTags;
using Talim.Erp.Srm.Application.Features.Contacts.Commands.UpdateContact;
using Talim.Erp.Srm.Application.Features.Contacts.Queries.ListContacts;
using WireContactItem = Talim.Erp.ApiContracts.Srm.Requests.CreateContactItem;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The contact endpoints hand the tags on: the list binds <c>tagIds</c> like its other catalogue filters, and
/// every write — create, the full update and the tags-only set — copies the wire field into the command. An
/// endpoint that dropped it would answer 200 and clear every tag the contact carries.
/// </summary>
public class ContactTagsEndpointTests
{
    private static readonly Guid A = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid B = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task List_binds_tagIds_like_the_catalogue_filters()
    {
        ListContactsQuery? captured = null;
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<PaginationResult<ContactListItemDto>>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<PaginationResult<ContactListItemDto>>>, CancellationToken>(
                (q, _) => captured = (ListContactsQuery)q)
            .Returns(ValueTask.FromResult(Result<PaginationResult<ContactListItemDto>>.Success(
                new PaginationResult<ContactListItemDto>([], 0, 1, 20))));

        var ep = Factory.Create<ListContactsEndpoint>(
            ctx => ctx.Request.QueryString = new QueryString($"?tagIds={A}&tagIds={B}"), mediator.Object);
        await ep.ExecuteAsync(CancellationToken.None);

        Assert.Equal(new[] { A, B }, captured!.TagIds);
    }

    [Fact]
    public async Task Create_forwards_each_entrys_tags()
    {
        CreateContactCommand? captured = null;
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<IReadOnlyList<ContactDto>>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<IReadOnlyList<ContactDto>>>, CancellationToken>(
                (c, _) => captured = (CreateContactCommand)c)
            .Returns(ValueTask.FromResult(Result<IReadOnlyList<ContactDto>>.Invalid(new ValidationError())));

        var ep = Factory.Create<CreateContactEndpoint>(mediator.Object);
        await ep.ExecuteAsync(
            new CreateContactRequest([new WireContactItem("Amina Yusuf", TagIds: [A, B])]), CancellationToken.None);

        Assert.Equal(new[] { A, B }, captured!.Contacts.Single().TagIds);
    }

    [Fact]
    public async Task Update_forwards_the_tags()
    {
        UpdateContactCommand? captured = null;
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<ContactDto>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<ContactDto>>, CancellationToken>((c, _) => captured = (UpdateContactCommand)c)
            .Returns(ValueTask.FromResult(Result<ContactDto>.NotFound()));

        var ep = Factory.Create<UpdateContactEndpoint>(
            ctx => ctx.Request.RouteValues["id"] = Guid.NewGuid().ToString(), mediator.Object);
        await ep.ExecuteAsync(new UpdateContactRequest("Amina Yusuf", TagIds: [A]), CancellationToken.None);

        Assert.Equal(new[] { A }, captured!.TagIds);
    }

    [Fact]
    public async Task SetTags_forwards_the_route_id_and_the_tags()
    {
        var id = Guid.NewGuid();
        SetContactTagsCommand? captured = null;
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<ContactDto>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<ContactDto>>, CancellationToken>((c, _) => captured = (SetContactTagsCommand)c)
            .Returns(ValueTask.FromResult(Result<ContactDto>.NotFound()));

        var ep = Factory.Create<SetContactTagsEndpoint>(
            ctx => ctx.Request.RouteValues["id"] = id.ToString(), mediator.Object);
        await ep.ExecuteAsync(new SetContactTagsRequest([A, B]), CancellationToken.None);

        Assert.Equal(id, captured!.Id);
        Assert.Equal(new[] { A, B }, captured.TagIds);
    }

    [Fact]
    public void SetTags_route_is_a_guid_constrained_child_of_the_contact()
    {
        Assert.Equal($"{ContactApiRoutes.Base}/{{id:guid}}/tags", ContactApiRoutes.SetTags);
    }
}
