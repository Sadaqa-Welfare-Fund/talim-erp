using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Api.Endpoints.Projects;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Projects.Queries.GetProjectLifecycle;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>The project lifecycle endpoint: the project id off the route, the lifecycle mapped to the wire, and a
/// missing project answered 404 the way the detail endpoint answers it.</summary>
public class GetProjectLifecycleEndpointTests
{
    private static readonly Guid ProjectId = Guid.NewGuid();
    private static readonly DateTimeOffset On = new(2026, 2, 10, 9, 0, 0, TimeSpan.Zero);

    private static GetProjectLifecycleEndpoint Endpoint(Result<ProjectLifecycleDto> answer, Action<GetProjectLifecycleQuery>? seen = null)
    {
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(It.IsAny<IRequest<Result<ProjectLifecycleDto>>>(), It.IsAny<CancellationToken>()))
            .Callback<IRequest<Result<ProjectLifecycleDto>>, CancellationToken>((q, _) => seen?.Invoke((GetProjectLifecycleQuery)q))
            .Returns(ValueTask.FromResult(answer));
        return Factory.Create<GetProjectLifecycleEndpoint>(
            ctx => ctx.Request.RouteValues["id"] = ProjectId.ToString(), mediator.Object);
    }

    [Fact]
    public async Task Maps_the_lifecycle_for_the_routed_project()
    {
        var actor = new UserRefDto(Guid.NewGuid(), "Felipe Assis");
        GetProjectLifecycleQuery? query = null;
        var endpoint = Endpoint(
            Result<ProjectLifecycleDto>.Success(new ProjectLifecycleDto(
                [new ProjectLifecycleEntryDto("Proposal", On, actor), new ProjectLifecycleEntryDto("Rejected", On, null)],
                "Out of scope", null)),
            q => query = q);

        var result = await endpoint.ExecuteAsync(CancellationToken.None);

        Assert.Equal(ProjectId, query?.ProjectId);
        var ok = Assert.IsType<Ok<ProjectLifecycleResponse>>(result.Result);
        Assert.Equal(["Proposal", "Rejected"], ok.Value!.Entries.Select(e => e.Status));
        Assert.Equal(On, ok.Value.Entries[0].OccurredOnUtc);
        Assert.Equal("Felipe Assis", ok.Value.Entries[0].Actor?.Name);
        Assert.Null(ok.Value.Entries[1].Actor);
        Assert.Equal("Out of scope", ok.Value.RejectionReason);
        Assert.Null(ok.Value.CancellationReason);
    }

    [Fact]
    public async Task A_missing_project_is_404()
    {
        var result = await Endpoint(Result<ProjectLifecycleDto>.NotFound()).ExecuteAsync(CancellationToken.None);

        var problem = Assert.IsType<ProblemHttpResult>(result.Result);
        Assert.Equal(StatusCodes.Status404NotFound, problem.StatusCode);
    }
}
