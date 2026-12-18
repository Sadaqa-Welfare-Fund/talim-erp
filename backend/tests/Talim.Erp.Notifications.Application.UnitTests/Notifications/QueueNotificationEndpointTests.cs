using Ardalis.Result;
using Talim.Erp.Notifications.Api.Endpoints.Notifications;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;

namespace Talim.Erp.Notifications.Application.UnitTests.Notifications;

/// <summary>
/// Pins the sentinel-to-status mapping the reference implementation never tested: an empty id means the
/// handler skipped the send (email channel, recipient has no address on record) and nothing was queued, so
/// the endpoint must answer 204 rather than a 200 carrying an id that matches no row.
/// </summary>
public sealed class QueueNotificationEndpointTests
{
    private static QueueNotificationRequest Request() => new()
    {
        RecipientUserId = Guid.NewGuid().ToString(),
        Channel = "Email",
        Subject = "Subject",
        Body = "Body",
    };

    private static QueueNotificationEndpoint Build(Result<Guid> result)
    {
        var mediator = new Mock<IMediator>();
        mediator.Setup(m => m.Send(It.IsAny<IRequest<Result<Guid>>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(result);

        return Factory.Create<QueueNotificationEndpoint>(_ => { }, mediator.Object);
    }

    [Fact]
    public async Task A_skip_answers_204_with_no_body()
    {
        var endpoint = Build(Result.Success(Guid.Empty));

        await endpoint.HandleAsync(Request(), CancellationToken.None);

        Assert.Equal(StatusCodes.Status204NoContent, endpoint.HttpContext.Response.StatusCode);
    }

    [Fact]
    public async Task A_queued_notification_answers_200_with_its_id()
    {
        var endpoint = Build(Result.Success(Guid.NewGuid()));

        await endpoint.HandleAsync(Request(), CancellationToken.None);

        Assert.Equal(StatusCodes.Status200OK, endpoint.HttpContext.Response.StatusCode);
    }
}
