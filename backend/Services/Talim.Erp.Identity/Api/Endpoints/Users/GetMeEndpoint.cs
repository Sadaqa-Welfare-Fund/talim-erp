using System.Security.Claims;
using Talim.Erp.ApiContracts.Identity.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Identity.Abstractions.Claims;
using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Application.Features.Users.Queries.GetUser;
using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Talim.Erp.Identity.Api.Endpoints.Users;

/// <summary>
/// <c>GET /api/identity/me</c> — the current user's self-read. Authentication only (no permission gate; every
/// authenticated user reads their own profile). Identity is token-first, enriched by the local mirror; authorization
/// (<c>permissions</c>, <c>roles</c>) is DB-backed (ADR-0009 C2) and fail-closed for an unmirrored/unassigned user.
/// </summary>
public sealed class GetMeEndpoint(
    IMediator mediator,
    ICurrentUserPermissions currentUserPermissions,
    IUserRoleRepository userRoleRepository)
    : EndpointWithoutRequest<Results<Ok<MeResponse>, UnauthorizedHttpResult>>
{
    private readonly IMediator _mediator = mediator;
    private readonly ICurrentUserPermissions _currentUserPermissions = currentUserPermissions;
    private readonly IUserRoleRepository _userRoleRepository = userRoleRepository;

    public override void Configure()
    {
        Get("/api/identity/me");
        Tags("Identity");
        Summary(summary =>
        {
            summary.Summary = "The current user's identity plus their DB-backed effective permissions and roles.";
        });
    }

    public override async Task<Results<Ok<MeResponse>, UnauthorizedHttpResult>> ExecuteAsync(CancellationToken ct)
    {
        var principal = User;
        var externalId = principal.GetSubjectId();
        if (string.IsNullOrWhiteSpace(externalId))
        {
            return TypedResults.Unauthorized();
        }

        // Permissions self-resolve from the DB (fail-closed) regardless of whether the mirror is enriched below.
        var permissions = (await _currentUserPermissions.GetPermissionsAsync(ct))
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();

        // Profile is token-first (talim parity): the JWT claims are the fresh, always-present source for a
        // self-read, so they are never overridden by the mirror — which may be a thin seed placeholder or unenriched
        // while the directory sync is unavailable.
        var username = principal.FindFirstValue("preferred_username") ?? externalId;
        var email = principal.FindFirstValue(ClaimTypes.Email) ?? principal.FindFirstValue("email");
        var firstName = principal.FindFirstValue(ClaimTypes.GivenName) ?? principal.FindFirstValue("given_name");
        var lastName = principal.FindFirstValue(ClaimTypes.Surname) ?? principal.FindFirstValue("family_name");
        var displayName = principal.FindFirstValue(ClaimTypes.Name) ?? principal.FindFirstValue("name");

        // The mirror supplies only what the token cannot: the canonical local id, active state, and the id for the
        // role lookup. roles/permissions stay DB-backed.
        Guid? id = null;
        var isActive = true;
        IReadOnlyList<string> roles = [];

        // IncludeDeleted: a deleted member still holding a token gets their local id and isActive=false (frontend
        // shows "Access revoked"), not the "no account yet" shape of an unmirrored user.
        var userResult = await _mediator.Send(new GetUserQuery(externalId, IncludeDeleted: true), ct);
        if (userResult.Status == ResultStatus.Ok)
        {
            var user = userResult.Value;
            id = user.Id;
            isActive = user.IsActive;
            roles = (await _userRoleRepository.ListRoleKeysByUserIdAsync(user.Id, ct))
                .OrderBy(r => r, StringComparer.Ordinal)
                .ToList();
        }

        if (string.IsNullOrWhiteSpace(displayName))
        {
            displayName = !string.IsNullOrWhiteSpace(firstName) || !string.IsNullOrWhiteSpace(lastName)
                ? $"{firstName} {lastName}".Trim()
                : username;
        }

        return TypedResults.Ok(new MeResponse(
            id, externalId, username, email, firstName, lastName, displayName, isActive, roles, permissions));
    }
}
