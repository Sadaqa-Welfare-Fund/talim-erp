using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Notifications.Application.Features.Preferences.Commands.UpsertNotificationPreference;
using Talim.Erp.Notifications.Domain.Enums;
using Talim.Erp.Web;
using FastEndpoints;
using Microsoft.AspNetCore.Http;

namespace Talim.Erp.Notifications.Api.Endpoints.Preferences;

/// <summary>
/// Sets the <em>caller's</em> opt-in state for a notification channel.
/// Gated with <c>notifications:preferences.manage</c> — the worked example of a module
/// permission key enforced at the API boundary (see <see cref="NotificationsPermissionManifest"/>) — while the
/// matching <c>GET</c> takes <c>notifications.access</c>: reading your own settings is part of using the
/// module, changing them is the managed act.
/// <para>
/// The body carried a <c>userId</c> until the inbox was built. That let a client set anybody's preference,
/// which is a worse hole than reading anybody's notifications: it silences them, and nothing afterwards looks
/// wrong. The subject is the caller now, and the body has no way to name another.
/// </para>
/// </summary>
public sealed class UpsertNotificationPreferenceEndpoint(IMediator mediator)
    : Endpoint<UpsertNotificationPreferenceRequest>
{
    private readonly IMediator _mediator = mediator;

    /// <inheritdoc />
    public override void Configure()
    {
        Put("/api/notifications/preferences");
        Policies(PermissionPolicy.For("notifications:preferences.manage"));
        Tags("Notifications");
        Summary(summary =>
        {
            summary.Summary = "Sets a user's opt-in or opt-out state for a notification channel.";
        });
    }

    /// <inheritdoc />
    public override async Task HandleAsync(UpsertNotificationPreferenceRequest req, CancellationToken ct)
    {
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

        var command = new UpsertNotificationPreferenceCommand(channel, req.IsEnabled);
        var result = await _mediator.Send(command, ct);

        if (result.IsSuccess)
        {
            HttpContext.Response.StatusCode = StatusCodes.Status204NoContent;
            return;
        }

        await result.ExecuteFailureAsync(HttpContext);
    }
}
