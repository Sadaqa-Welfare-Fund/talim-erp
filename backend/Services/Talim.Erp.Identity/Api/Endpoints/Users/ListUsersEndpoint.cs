using Talim.Erp.ApiContracts.Common;
using Talim.Erp.ApiContracts.Identity.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Identity.Application.Features.Users.Queries.ListUsers;
using Talim.Erp.Identity.Application.Mappers;
using Talim.Erp.Web;
using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using AuthzPermissions = Talim.Erp.Identity.Abstractions.Authorization.Permissions;

namespace Talim.Erp.Identity.Api.Endpoints.Users;

public sealed class ListUsersEndpoint(IMediator mediator) : EndpointWithoutRequest<Results<Ok<PagedResponse<UserResponse>>, ProblemHttpResult>>
{
    private readonly IMediator _mediator = mediator;

    public override void Configure()
    {
        Get("/api/identity/users");
        Policies(PermissionPolicy.For(AuthzPermissions.AuthzRead));
        Tags("Identity");
        Summary(summary =>
        {
            summary.Summary = "Lists users (paginated). Optional filters: search (name/email), role (key), includeInactive.";
        });
    }

    public override async Task<Results<Ok<PagedResponse<UserResponse>>, ProblemHttpResult>> ExecuteAsync(CancellationToken ct)
    {
        var page = Query<int?>("page") ?? 1;
        var pageSize = Query<int?>("pageSize") ?? 20;
        var search = Query<string?>("search", isRequired: false);
        var role = Query<string?>("role", isRequired: false);
        var includeInactive = Query<bool?>("includeInactive", isRequired: false) ?? false;

        var result = await _mediator.Send(new ListUsersQuery(page, pageSize, search, role, includeInactive), ct);

        return result.Status switch
        {
            ResultStatus.Ok => TypedResults.Ok(new PagedResponse<UserResponse>(
                result.Value.Items.Select(UserMapper.ToResponse).ToList(),
                result.Value.PageNumber,
                result.Value.PageSize,
                result.Value.TotalCount,
                result.Value.TotalPages)),
            ResultStatus.Invalid => result.ToProblem(StatusCodes.Status400BadRequest),
            _ => result.ToProblem()
        };
    }
}
