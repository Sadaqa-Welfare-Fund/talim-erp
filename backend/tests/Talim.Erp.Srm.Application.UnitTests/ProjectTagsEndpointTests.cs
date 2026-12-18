using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Talim.Erp.ApiContracts.Srm.Requests;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Api.Endpoints.Projects;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Projects.Commands.CreateProject;
using Talim.Erp.Srm.Application.Features.Projects.Commands.UpdateProject;
using Talim.Erp.Srm.Application.Features.Projects.Queries.ListProjects;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The three project endpoints hand the tags on: the list binds <c>tagIds</c> like its id filters, and both
/// writes copy the wire field into the command. An endpoint that dropped it would answer 200 and — on the
/// full-replace update — clear every tag the project carries.
/// </summary>
public class ProjectTagsEndpointTests
{
    private static readonly Guid A = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid B = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public async Task List_binds_tagIds()
    {
        ListProjectsQuery? captured = null;
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<PaginationResult<ProjectListItemDto>>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<PaginationResult<ProjectListItemDto>>>, CancellationToken>(
                (q, _) => captured = (ListProjectsQuery)q)
            .Returns(ValueTask.FromResult(Result<PaginationResult<ProjectListItemDto>>.Success(
                new PaginationResult<ProjectListItemDto>([], 0, 1, 20))));

        var ep = Factory.Create<ListProjectsEndpoint>(
            ctx => ctx.Request.QueryString = new QueryString($"?tagIds={A}&tagIds={B}"), mediator.Object);
        await ep.ExecuteAsync(CancellationToken.None);

        Assert.Equal(new[] { A, B }, captured!.TagIds);
    }

    [Fact]
    public async Task Create_forwards_the_tags()
    {
        CreateProjectCommand? captured = null;
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<ProjectDto>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<ProjectDto>>, CancellationToken>((c, _) => captured = (CreateProjectCommand)c)
            .Returns(ValueTask.FromResult(Result<ProjectDto>.Invalid(new ValidationError())));

        var ep = Factory.Create<CreateProjectEndpoint>(mediator.Object);
        await ep.ExecuteAsync(new CreateProjectRequest("Wells", TagIds: [A, B]), CancellationToken.None);

        Assert.Equal(new[] { A, B }, captured!.TagIds);
    }

    [Fact]
    public async Task Update_forwards_the_tags()
    {
        UpdateProjectCommand? captured = null;
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<ProjectDto>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<ProjectDto>>, CancellationToken>((c, _) => captured = (UpdateProjectCommand)c)
            .Returns(ValueTask.FromResult(Result<ProjectDto>.NotFound()));

        var ep = Factory.Create<UpdateProjectEndpoint>(
            ctx => ctx.Request.RouteValues["id"] = Guid.NewGuid().ToString(), mediator.Object);
        await ep.ExecuteAsync(new UpdateProjectRequest("Wells", TagIds: [A]), CancellationToken.None);

        Assert.Equal(new[] { A }, captured!.TagIds);
    }
}
