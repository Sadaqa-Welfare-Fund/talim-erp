using System.Security.Claims;
using Talim.Erp.ApiContracts.Identity.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Identity.Api.Endpoints.Users;
using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Application.DTOs;
using Talim.Erp.Identity.Application.Features.Users.Queries.GetUser;
using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Talim.Erp.Identity.Application.UnitTests.Authorization;

public sealed class GetMeEndpointTests
{
    private const string Sub = "kc-sub-me";

    private static ClaimsPrincipal Principal(params Claim[] claims)
        => new(new ClaimsIdentity(claims, "test"));

    // A token carrying a full profile (the shape sadaqa's Keycloak issues).
    private static Claim[] ProfileClaims() =>
    [
        new Claim(ClaimTypes.NameIdentifier, Sub),
        new Claim("preferred_username", "felipe"),
        new Claim(ClaimTypes.Email, "felipe@x.com"),
        new Claim(ClaimTypes.GivenName, "Felipe"),
        new Claim(ClaimTypes.Surname, "A"),
        new Claim(ClaimTypes.Name, "Felipe A"),
    ];

    private static (Mock<IMediator> mediator, Mock<ICurrentUserPermissions> perms, Mock<IUserRoleRepository> userRoles) Mocks()
        => (new Mock<IMediator>(), new Mock<ICurrentUserPermissions>(), new Mock<IUserRoleRepository>());

    [Fact]
    public async Task Unauthenticated_returns_401()
    {
        var (mediator, perms, userRoles) = Mocks();
        var ep = Factory.Create<GetMeEndpoint>(_ => { }, mediator.Object, perms.Object, userRoles.Object);

        var result = await ep.ExecuteAsync(CancellationToken.None);

        Assert.IsType<UnauthorizedHttpResult>(result.Result);
    }

    [Fact]
    public async Task Profile_comes_from_token_id_and_roles_from_mirror()
    {
        var (mediator, perms, userRoles) = Mocks();
        var localId = Guid.NewGuid();

        // Thin placeholder mirror row (username = sub, null email/names) — the token must win over it.
        var dto = new UserDto(localId, Sub, Sub, null, null, null, Sub, IsActive: true, DateTimeOffset.UtcNow, Roles: []);
        mediator.Setup(m => m.Send(It.IsAny<IRequest<Result<UserDto>>>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.FromResult(Result<UserDto>.Success(dto)));

        perms.Setup(p => p.GetPermissionsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlySet<string>)new HashSet<string> { "srm:projects.read" });

        userRoles.Setup(r => r.ListRoleKeysByUserIdAsync(localId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(["platform-admin"]);

        var ep = Factory.Create<GetMeEndpoint>(
            ctx => ctx.User = Principal(ProfileClaims()),
            mediator.Object, perms.Object, userRoles.Object);

        var result = await ep.ExecuteAsync(CancellationToken.None);

        var ok = Assert.IsType<Ok<MeResponse>>(result.Result);
        // Profile from the TOKEN, not the placeholder mirror.
        Assert.Equal("felipe", ok.Value!.Username);
        Assert.Equal("felipe@x.com", ok.Value.Email);
        Assert.Equal("Felipe", ok.Value.FirstName);
        Assert.Equal("A", ok.Value.LastName);
        Assert.Equal("Felipe A", ok.Value.DisplayName);
        // id / isActive from the mirror; roles + permissions from the DB.
        Assert.Equal(localId, ok.Value.Id);
        Assert.True(ok.Value.IsActive);
        Assert.Contains("platform-admin", ok.Value.Roles);
        Assert.Contains("srm:projects.read", ok.Value.Permissions);
    }

    [Fact]
    public async Task Unmirrored_user_gets_token_profile_null_id_empty_access()
    {
        var (mediator, perms, userRoles) = Mocks();

        mediator.Setup(m => m.Send(It.IsAny<IRequest<Result<UserDto>>>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.FromResult(Result<UserDto>.NotFound()));

        perms.Setup(p => p.GetPermissionsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlySet<string>)new HashSet<string>());

        var ep = Factory.Create<GetMeEndpoint>(
            ctx => ctx.User = Principal(ProfileClaims()),
            mediator.Object, perms.Object, userRoles.Object);

        var result = await ep.ExecuteAsync(CancellationToken.None);

        var ok = Assert.IsType<Ok<MeResponse>>(result.Result);
        Assert.Null(ok.Value!.Id);
        Assert.Equal("felipe", ok.Value.Username);
        Assert.Equal("felipe@x.com", ok.Value.Email);
        Assert.Empty(ok.Value.Permissions);
        Assert.Empty(ok.Value.Roles);
        userRoles.Verify(r => r.ListRoleKeysByUserIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Deleted_caller_gets_local_id_inactive_and_no_access()
    {
        var (mediator, perms, userRoles) = Mocks();
        var localId = Guid.NewGuid();
        var dto = new UserDto(localId, Sub, "felipe", null, null, null, "felipe", IsActive: false, DateTimeOffset.UtcNow, Roles: []);

        // Only a lookup that includes deleted users finds the row.
        mediator.Setup(m => m.Send(It.IsAny<IRequest<Result<UserDto>>>(), It.IsAny<CancellationToken>()))
            .Returns((IRequest<Result<UserDto>> q, CancellationToken _) => ValueTask.FromResult(
                ((GetUserQuery)q).IncludeDeleted ? Result<UserDto>.Success(dto) : Result<UserDto>.NotFound()));
        perms.Setup(p => p.GetPermissionsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlySet<string>)new HashSet<string>());
        userRoles.Setup(r => r.ListRoleKeysByUserIdAsync(localId, It.IsAny<CancellationToken>())).ReturnsAsync([]);

        var ep = Factory.Create<GetMeEndpoint>(
            ctx => ctx.User = Principal(ProfileClaims()),
            mediator.Object, perms.Object, userRoles.Object);

        var result = await ep.ExecuteAsync(CancellationToken.None);

        var ok = Assert.IsType<Ok<MeResponse>>(result.Result);
        Assert.Equal(localId, ok.Value!.Id);
        Assert.False(ok.Value.IsActive);
        Assert.Empty(ok.Value.Permissions);
        Assert.Empty(ok.Value.Roles);
    }
}
