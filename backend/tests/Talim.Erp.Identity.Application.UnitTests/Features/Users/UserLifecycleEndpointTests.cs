using Talim.Erp.Identity.Api.Endpoints.Users;
using Talim.Erp.Identity.Application.Contracts.Services;
using Talim.Erp.Identity.Application.Features.Users.Commands.DeactivateUser;
using Talim.Erp.Identity.Application.Features.Users.Commands.DeleteUser;
using Talim.Erp.Identity.Application.Features.Users.Commands.ReactivateUser;
using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Talim.Erp.Identity.Application.UnitTests.Features.Users;

/// <summary>Result → HTTP mapping of the lifecycle endpoints: 204 / 404 / 409 / 502 (Keycloak refusal) / 500.</summary>
public sealed class UserLifecycleEndpointTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    public static TheoryData<Result, int?> Outcomes => new()
    {
        { Result.Success(), null },
        { Result.NotFound(UserLifecycleMessages.NotFound), StatusCodes.Status404NotFound },
        { Result.Conflict(UserLifecycleMessages.Self), StatusCodes.Status409Conflict },
        { Result.Unavailable(UserLifecycleMessages.DirectoryForbidden), StatusCodes.Status502BadGateway },
        { Result.Error("boom"), StatusCodes.Status500InternalServerError },
    };

    private static Mock<IMediator> MediatorReturning(Result result)
    {
        var mediator = new Mock<IMediator>();
        mediator.Setup(m => m.Send(It.IsAny<IRequest<Result>>(), It.IsAny<CancellationToken>())).ReturnsAsync(result);
        return mediator;
    }

    private static void WithRouteId(HttpContext ctx) => ctx.Request.RouteValues["id"] = UserId.ToString();

    private static void AssertMapped(Microsoft.AspNetCore.Http.IResult actual, Result result, int? expectedStatus)
    {
        if (expectedStatus is null)
        {
            Assert.IsType<NoContent>(actual);
            return;
        }

        var problem = Assert.IsType<ProblemHttpResult>(actual);
        Assert.Equal(expectedStatus, problem.StatusCode);
        Assert.Equal(string.Join(Environment.NewLine, result.Errors), problem.ProblemDetails.Detail);
        if (expectedStatus == StatusCodes.Status502BadGateway)
        {
            Assert.Equal("Bad Gateway", problem.ProblemDetails.Title);
        }
    }

    [Theory]
    [MemberData(nameof(Outcomes))]
    public async Task Deactivate_maps_result_and_sends_the_route_id(Result result, int? expectedStatus)
    {
        var mediator = MediatorReturning(result);
        var endpoint = Factory.Create<DeactivateUserEndpoint>(WithRouteId, mediator.Object);

        var response = await endpoint.ExecuteAsync(CancellationToken.None);

        AssertMapped(response.Result, result, expectedStatus);
        mediator.Verify(m => m.Send(
            It.Is<IRequest<Result>>(r => r is DeactivateUserCommand && ((DeactivateUserCommand)r).UserId == UserId),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [MemberData(nameof(Outcomes))]
    public async Task Reactivate_maps_result_and_sends_the_route_id(Result result, int? expectedStatus)
    {
        var mediator = MediatorReturning(result);
        var endpoint = Factory.Create<ReactivateUserEndpoint>(WithRouteId, mediator.Object);

        var response = await endpoint.ExecuteAsync(CancellationToken.None);

        AssertMapped(response.Result, result, expectedStatus);
        mediator.Verify(m => m.Send(
            It.Is<IRequest<Result>>(r => r is ReactivateUserCommand && ((ReactivateUserCommand)r).UserId == UserId),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [MemberData(nameof(Outcomes))]
    public async Task Delete_maps_result_and_sends_the_route_id(Result result, int? expectedStatus)
    {
        var mediator = MediatorReturning(result);
        var endpoint = Factory.Create<DeleteUserEndpoint>(WithRouteId, mediator.Object);

        var response = await endpoint.ExecuteAsync(CancellationToken.None);

        AssertMapped(response.Result, result, expectedStatus);
        mediator.Verify(m => m.Send(
            It.Is<IRequest<Result>>(r => r is DeleteUserCommand && ((DeleteUserCommand)r).UserId == UserId),
            It.IsAny<CancellationToken>()), Times.Once);
    }
}

public sealed class AssignUserRoleEndpointConflictTests
{
    [Fact]
    public async Task Inactive_member_conflict_maps_to_409_with_the_message()
    {
        var mediator = new Mock<IMediator>();
        mediator.Setup(m => m.Send(It.IsAny<IRequest<Result>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Conflict(UserLifecycleMessages.ReactivateBeforeAssign));
        var endpoint = Factory.Create<AssignUserRoleEndpoint>(
            ctx => ctx.Request.RouteValues["id"] = Guid.NewGuid().ToString(), mediator.Object);

        var response = await endpoint.ExecuteAsync(new AssignUserRoleRequest { RoleKey = "viewer" }, CancellationToken.None);

        var problem = Assert.IsType<ProblemHttpResult>(response.Result);
        Assert.Equal(StatusCodes.Status409Conflict, problem.StatusCode);
        Assert.Equal(UserLifecycleMessages.ReactivateBeforeAssign, problem.ProblemDetails.Detail);
    }
}

public sealed class RevokeUserRoleEndpointConflictTests
{
    [Fact]
    public async Task Last_access_manager_conflict_maps_to_409_with_the_message()
    {
        var mediator = new Mock<IMediator>();
        mediator.Setup(m => m.Send(It.IsAny<IRequest<Result>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.Conflict(UserLifecycleMessages.LastAccessManager));
        var endpoint = Factory.Create<RevokeUserRoleEndpoint>(ctx =>
        {
            ctx.Request.RouteValues["id"] = Guid.NewGuid().ToString();
            ctx.Request.RouteValues["roleId"] = Guid.NewGuid().ToString();
        }, mediator.Object);

        var response = await endpoint.ExecuteAsync(CancellationToken.None);

        var problem = Assert.IsType<ProblemHttpResult>(response.Result);
        Assert.Equal(StatusCodes.Status409Conflict, problem.StatusCode);
        Assert.Equal(UserLifecycleMessages.LastAccessManager, problem.ProblemDetails.Detail);
    }
}
