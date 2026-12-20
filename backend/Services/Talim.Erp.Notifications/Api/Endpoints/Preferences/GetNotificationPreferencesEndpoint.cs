using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Notifications.Constants;
using Talim.Erp.ApiContracts.Notifications.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Notifications.Application.Features.Preferences.Queries.GetNotificationPreferences;
using Talim.Erp.Web;

namespace Talim.Erp.Notifications.Api.Endpoints.Preferences;

/// <summary>
/// The caller's channel preferences — every channel, with the ones they have never set reported as enabled,
/// which is how the dispatcher treats an absent row.
///
/// <para>
/// Gated with <c>notifications.access</c> rather than <c>notifications:preferences.manage</c>, which the
/// matching <c>PUT</c> keeps. Reading your own settings is part of using the module; changing them is the
/// managed act. A settings screen that could only write would have nothing to show the user.
/// </para>
/// </summary>
public sealed class GetNotificationPreferencesEndpoint(IMediator mediator)
    : EndpointWithoutRequest<Results<Ok<IReadOnlyCollection<NotificationPreferenceResponse>>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get(NotificationApiRoutes.Preferences);
        Policies(PermissionPolicy.For("notifications.access"));
        Tags("Notifications");
        Summary(s => s.Summary = "Reads the caller's notification channel preferences.");
    }

    public override async Task<Results<Ok<IReadOnlyCollection<NotificationPreferenceResponse>>, ProblemHttpResult>> ExecuteAsync(
        CancellationToken ct)
    {
        var result = await _mediator.Send(new GetNotificationPreferencesQuery(), ct);

        if (result.Status is not ResultStatus.Ok)
        {
            return result.ToProblem();
        }

        IReadOnlyCollection<NotificationPreferenceResponse> preferences =
            [.. result.Value.Select(dto => new NotificationPreferenceResponse(dto.Channel, dto.IsEnabled))];

        return TypedResults.Ok(preferences);
    }
}
