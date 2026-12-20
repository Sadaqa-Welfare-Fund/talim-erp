using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Common;
using Talim.Erp.ApiContracts.Notifications.Constants;
using Talim.Erp.ApiContracts.Notifications.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Notifications.Application.Features.Notifications.Queries.GetUserNotifications;
using Talim.Erp.Web;

namespace Talim.Erp.Notifications.Api.Endpoints.Notifications;

/// <summary>
/// The caller's inbox — paged, newest first, in-app only, with the unread count for the whole inbox.
///
/// <para>
/// Reads nothing about <em>who</em> off the request. The recipient is the authenticated caller, resolved in the
/// handler, and there is no parameter through which a client could ask for somebody else.
/// </para>
/// </summary>
public sealed class GetNotificationInboxEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<NotificationInboxResponse>, ValidationProblem, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(NotificationApiRoutes.Inbox);
        Policies(PermissionPolicy.For("notifications.access"));
        Tags("Notifications");
        Summary(s => s.Summary = "Lists the caller's notifications (paged, newest first) with an unread count.");
    }

    public override async Task<Results<Ok<NotificationInboxResponse>, ValidationProblem, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        var query = new GetUserNotificationsQuery(
            Query<int?>("pageNumber", isRequired: false) ?? 1,
            Query<int?>("pageSize", isRequired: false) ?? 20,
            Query<bool?>("unreadOnly", isRequired: false) ?? false);

        var result = await _mediator.Send(query, ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(new NotificationInboxResponse(
                new PagedResponse<NotificationInboxItemResponse>(
                    result.Value.Page.Items
                        .Select(dto => new NotificationInboxItemResponse(
                            dto.Id, dto.Subject, dto.Body, dto.CreatedUtc, dto.ReadAt, dto.ActionUrl))
                        .ToList(),
                    result.Value.Page.PageNumber,
                    result.Value.Page.PageSize,
                    result.Value.Page.TotalCount,
                    result.Value.Page.TotalPages),
                result.Value.UnreadCount)),
            ResultStatus.Invalid => result.ToValidationProblem(),
            _ => result.ToProblem(),
        };
    }
}
