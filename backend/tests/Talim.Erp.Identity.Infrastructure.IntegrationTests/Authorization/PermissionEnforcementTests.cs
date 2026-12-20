using System.Security.Claims;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Identity.Application.Contracts.Authorization;
using Talim.Erp.Identity.Application.Contracts.Persistence;
using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.Identity.Domain.ValueObjects;
using Talim.Erp.Identity.Infrastructure.Authorization;
using Talim.Erp.Identity.Infrastructure.IntegrationTests.Helpers;
using Talim.Erp.Identity.Infrastructure.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Talim.Erp.Identity.Infrastructure.IntegrationTests.Authorization;

/// <summary>
/// End-to-end permission enforcement under ADR-0009: the resolver derives permissions from the DB
/// (subject → local user → <c>UserRole</c> → role→permission map), fail-closed for an unmirrored, inactive, or
/// unassigned user; NOT from JWT role claims.
/// </summary>
public sealed class PermissionEnforcementTests
{
    private const string Subject = "test-sub";

    private static async Task<bool> EvaluateAsync(string[] assignedRoleKeys, bool userActive = true)
    {
        await using var harness = await TestIdentityDbContextFactory.CreateSharedAsync();

        var qaAdmin = Role.Create("qa-admin", null);
        var perm = Permission.Create("authz.read", "Read authz", isSystem: true);
        harness.Context.Roles.Add(qaAdmin);
        harness.Context.Permissions.Add(perm);
        harness.Context.RolePermissions.Add(RolePermission.Create(qaAdmin.Id, perm.Id));
        harness.Context.AuthzMapVersions.Add(AuthzMapVersion.Initial());

        var user = User.Create(ExternalUserId.From(Subject), "tester", "tester@x.com", null, null, DateTimeOffset.UtcNow);
        if (!userActive)
        {
            user.Deactivate();
        }
        harness.Context.Users.Add(user);

        foreach (var key in assignedRoleKeys)
        {
            var role = key == qaAdmin.Key ? qaAdmin : Role.Create(key, null);
            if (!ReferenceEquals(role, qaAdmin))
            {
                harness.Context.Roles.Add(role);
            }
            harness.Context.UserRoles.Add(UserRole.Create(user.Id, role.Id));
        }

        await harness.Context.SaveChangesAsync();

        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, Subject)], "test"));

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMemoryCache();
        harness.RegisterDbContext(services);
        services.AddScoped<IPermissionMapStore, PermissionMapStore>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IUserRoleRepository, UserRoleRepository>();
        services.AddSingleton<IPermissionMapCache, PermissionMapCache>();
        services.AddSingleton<IHttpContextAccessor>(
            new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = principal } });
        services.AddScoped<ICurrentUserPermissions, CurrentUserPermissions>();
        await using var provider = services.BuildServiceProvider();

        await using var scope = provider.CreateAsyncScope();
        var handler = new PermissionAuthorizationHandler(
            scope.ServiceProvider.GetRequiredService<ICurrentUserPermissions>());
        var context = new AuthorizationHandlerContext(
            [new PermissionRequirement("authz.read")], principal, resource: null);
        await handler.HandleAsync(context);
        return context.HasSucceeded;
    }

    [Fact] public async Task User_with_mapped_role_is_authorized() => Assert.True(await EvaluateAsync(["qa-admin"]));
    [Fact] public async Task User_with_unmapped_role_is_denied()   => Assert.False(await EvaluateAsync(["bob"]));
    [Fact] public async Task User_with_no_roles_is_denied()        => Assert.False(await EvaluateAsync([]));
    [Fact] public async Task Inactive_user_is_denied()             => Assert.False(await EvaluateAsync(["qa-admin"], userActive: false));
}
