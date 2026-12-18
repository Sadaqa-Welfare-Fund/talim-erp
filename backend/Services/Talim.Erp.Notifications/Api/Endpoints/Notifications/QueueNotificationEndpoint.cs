using Talim.Erp.ApiContracts.Notifications.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Notifications.Application.Features.Notifications.Commands.QueueNotification;
using Talim.Erp.Notifications.Domain.Enums;
using Talim.Erp.Web;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;

namespace Talim.Erp.Notifications.Api.Endpoints.Notifications;

/// <summary>
/// API endpoint that queues notifications for asynchronous dispatch.
/// Gated on <c>notifications.access</c> — queuing a notification is a privileged action, so it must
/// never be reachable anonymously (before an IdP is configured the gateway sets no fallback policy).
/// Tighten to a dedicated send permission if send authority should be separated from module access.
/// </summary>
public sealed class QueueNotificationEndpoint(IMediator mediator)
    : Endpoint<QueueNotificationRequest, QueueNotificationResponse>
{
    private readonly IMediator _mediator = mediator;

    /// <inheritdoc />
    public override void Configure()
    {
        Post("/api/notifications");
        Policies(PermissionPolicy.For("notifications.access"));
        Tags("Notifications");
        Description(d => d.Produces(StatusCodes.Status204NoContent));
    }

    /// <inheritdoc />
    public override async Task HandleAsync(QueueNotificationRequest req, CancellationToken ct)
    {
        // QueueNotificationRequestValidator already rejects an unknown channel with a 400; this is the
        // defensive fallback so an unrecognized channel never reaches FromName (which would throw → 500).
        if (!NotificationChannel.TryFromName(req.Channel, ignoreCase: true, out var channel))
        {
            await TypedResults.ValidationProblem(
                    new Dictionary<string, string[]>
                    {
                        ["Channel"] = [$"Unknown notification channel '{req.Channel}'."]
                    })
                .ExecuteAsync(HttpContext);
            return;
        }

        var command = new QueueNotificationCommand(
            req.RecipientUserId,
            req.RecipientEmail,
            req.RecipientPhoneNumber,
            channel,
            req.Subject,
            req.Body,
            req.TemplateKey,
            req.Metadata,
            req.ScheduledSendUtc,
            req.CorrelationId);

        var result = await _mediator.Send(command, ct);

        if (result.IsSuccess)
        {
            // An empty id means the handler skipped the send (email channel, recipient has no address on
            // record). Nothing was queued — don't hand back an id that matches no row.
            if (result.Value == Guid.Empty)
            {
                await TypedResults.NoContent().ExecuteAsync(HttpContext);
                return;
            }

            await TypedResults.Ok(new QueueNotificationResponse(result.Value)).ExecuteAsync(HttpContext);
            return;
        }

        await result.ExecuteFailureAsync(HttpContext);
    }
}
