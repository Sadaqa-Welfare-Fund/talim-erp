using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Notifications.Constants;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Notifications.Application.Features.Notifications.Commands.MarkAllNotificationsRead;
using Talim.Erp.Web;

namespace Talim.Erp.Notifications.Api.Endpoints.Notifications;

/// <summary>
/// Clears the caller's unread inbox in one statement. Succeeds whether or not anything was unread — "clear my
/// inbox" on an empty inbox has succeeded.
/// </summary>
public sealed class MarkAllNotificationsReadEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<NoContent, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Post(NotificationApiRoutes.MarkAllRead);
        Policies(PermissionPolicy.For("notifications.access"));
        Tags("Notifications");
        Summary(s => s.Summary = "Marks all of the caller's unread notifications read.");
    }

    public override async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        var result = await _mediator.Send(new MarkAllNotificationsReadCommand(), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.NoContent(),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
