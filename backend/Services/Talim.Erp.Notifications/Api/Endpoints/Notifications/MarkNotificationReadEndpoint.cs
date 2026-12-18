using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Notifications.Constants;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Notifications.Application.Features.Notifications.Commands.MarkNotificationRead;
using Talim.Erp.Web;

namespace Talim.Erp.Notifications.Api.Endpoints.Notifications;

/// <summary>
/// Marks one of the caller's notifications read. Idempotent: marking an already-read notification succeeds and
/// leaves its original read time alone.
///
/// <para>
/// The route carries the notification id and nothing else. The recipient it must belong to is the caller, and
/// it is enforced inside the update's own predicate rather than by a comparison the endpoint could omit.
/// </para>
/// </summary>
public sealed class MarkNotificationReadEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<NoContent, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Post(NotificationApiRoutes.MarkRead);
        Policies(PermissionPolicy.For("notifications.access"));
        Tags("Notifications");
        Summary(s => s.Summary = "Marks one of the caller's notifications read (idempotent).");
    }

    public override async Task<Results<NoContent, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        var result = await _mediator.Send(new MarkNotificationReadCommand(Route<Guid>("id")), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.NoContent(),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
