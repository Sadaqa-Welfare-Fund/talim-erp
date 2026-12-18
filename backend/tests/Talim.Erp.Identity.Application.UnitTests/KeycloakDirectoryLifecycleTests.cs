using System.Net;
using Talim.Erp.Identity.Infrastructure.Options;
using Talim.Erp.Identity.Infrastructure.Services;
using Talim.Erp.SharedKernel.Exceptions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Talim.Erp.Identity.Application.UnitTests;

/// <summary>
/// Lifecycle calls on the Keycloak Admin API (deactivate / reactivate / delete a member). A refusal must surface as
/// <see cref="KeycloakAdminException"/> carrying status + body, so a 403 (service account lacks manage-users) is
/// distinguishable from any other fault; a 404 is success except when re-enabling.
/// </summary>
public class KeycloakDirectoryLifecycleTests
{
    private const string UserId = "kc-123";

    [Theory]
    [InlineData(false, "{\"enabled\":false}")]
    [InlineData(true, "{\"enabled\":true}")]
    public async Task SetUserEnabledAsync_puts_only_the_enabled_flag_on_the_lookup_url(bool enabled, string expectedBody)
    {
        var handler = new StubHandler(HttpStatusCode.NoContent);
        var client = CreateClient(handler);

        await client.SetUserEnabledAsync(UserId, enabled);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Equal("http://kc/admin/realms/talim/users/kc-123", request.Uri);
        Assert.Equal(expectedBody, request.Body);
    }

    [Fact]
    public async Task LogoutUserAsync_posts_to_the_logout_url()
    {
        var handler = new StubHandler(HttpStatusCode.NoContent);
        var client = CreateClient(handler);

        await client.LogoutUserAsync(UserId);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("http://kc/admin/realms/talim/users/kc-123/logout", request.Uri);
    }

    [Fact]
    public async Task Disable_on_missing_user_is_success()
    {
        var client = CreateClient(new StubHandler(HttpStatusCode.NotFound));

        await client.SetUserEnabledAsync(UserId, false);
    }

    [Fact]
    public async Task Enable_on_missing_user_throws_with_404()
    {
        var client = CreateClient(new StubHandler(HttpStatusCode.NotFound, "{\"error\":\"User not found\"}"));

        var ex = await Assert.ThrowsAsync<KeycloakAdminException>(() => client.SetUserEnabledAsync(UserId, true));

        Assert.Equal(HttpStatusCode.NotFound, ex.Status);
    }

    [Fact]
    public async Task Logout_on_missing_user_is_success()
    {
        var client = CreateClient(new StubHandler(HttpStatusCode.NotFound));

        await client.LogoutUserAsync(UserId);
    }

    [Fact]
    public async Task Delete_on_missing_user_is_success()
    {
        var client = CreateClient(new StubHandler(HttpStatusCode.NotFound));

        await client.DeleteUserAsync(UserId);
    }

    public static TheoryData<string> LifecycleCalls => new() { "disable", "enable", "logout", "delete" };

    [Theory]
    [MemberData(nameof(LifecycleCalls))]
    public async Task Forbidden_throws_KeycloakAdminException_keeping_status_and_body(string call)
    {
        const string body = "{\"error\":\"HTTP 403 Forbidden\"}";
        var client = CreateClient(new StubHandler(HttpStatusCode.Forbidden, body));

        var ex = await Assert.ThrowsAsync<KeycloakAdminException>(() => Invoke(client, call));

        Assert.Equal(HttpStatusCode.Forbidden, ex.Status);
        Assert.Equal(body, ex.Body);
    }

    private static Task Invoke(KeycloakDirectoryClient client, string call) => call switch
    {
        "disable" => client.SetUserEnabledAsync(UserId, false),
        "enable" => client.SetUserEnabledAsync(UserId, true),
        "logout" => client.LogoutUserAsync(UserId),
        "delete" => client.DeleteUserAsync(UserId),
        _ => throw new ArgumentOutOfRangeException(nameof(call)),
    };

    private static KeycloakDirectoryClient CreateClient(StubHandler handler)
    {
        var httpClient = new HttpClient(handler) { BaseAddress = new Uri("http://kc/admin/realms/talim/") };
        var options = Options.Create(new KeycloakOptions { Realm = "talim" });
        return new KeycloakDirectoryClient(httpClient, options, NullLogger<KeycloakDirectoryClient>.Instance);
    }

    private sealed record CapturedRequest(HttpMethod Method, string Uri, string? Body);

    private sealed class StubHandler(HttpStatusCode status, string body = "") : HttpMessageHandler
    {
        public List<CapturedRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var content = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new CapturedRequest(request.Method, request.RequestUri!.ToString(), content));
            return new HttpResponseMessage(status) { Content = new StringContent(body) };
        }
    }
}
