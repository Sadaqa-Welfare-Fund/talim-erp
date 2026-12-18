namespace Talim.Erp.Notifications.Infrastructure.Options;

/// <summary>
/// Where the web portal lives, for composing absolute links in rendered notifications
/// (templates use <c>{{PortalUrl}}{{ActionUrl}}</c>). The default is the frontend dev origin; production
/// MUST configure <c>Notifications:Portal:BaseUrl</c> or CTAs silently point at localhost — an
/// annotation-less ValidateOnStart cannot catch a value that is merely wrong for the environment.
/// </summary>
public sealed class PortalOptions
{
    /// <summary>Absolute origin of the portal; a trailing slash is trimmed at use.</summary>
    public string BaseUrl { get; set; } = "http://localhost:3000";
}
