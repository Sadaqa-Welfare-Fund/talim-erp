using System.Net;

namespace Talim.Erp.SharedKernel.Exceptions;

/// <summary>
/// Thrown when the Keycloak Admin API refuses a call — as opposed to
/// <see cref="IdentityServerUnreachableException"/>, which means it could not be reached at all.
/// <para>
/// The response <see cref="Body"/> is retained deliberately. <c>EnsureSuccessStatusCode()</c> discards it, which
/// makes an ordinary business outcome (a duplicate email is <c>409</c>) indistinguishable from a genuine fault, and
/// leaves the cause of an authorization failure (<c>403</c> when the service account lacks a realm-management role)
/// invisible. Callers classify on <see cref="Status"/>; the <see cref="Body"/> belongs in the log, not in a
/// response — see <c>ErrorHandlingMiddleware</c>, which redacts exception detail outside Development because
/// upstream messages can carry secrets.
/// </para>
/// </summary>
public sealed class KeycloakAdminException : Exception
{
    public KeycloakAdminException(HttpStatusCode status, string body)
        : base($"Keycloak Admin API returned {(int)status} ({status}).")
    {
        Status = status;
        Body = body;
    }

    public KeycloakAdminException(HttpStatusCode status, string body, Exception innerException)
        : base($"Keycloak Admin API returned {(int)status} ({status}).", innerException)
    {
        Status = status;
        Body = body;
    }

    /// <summary>The status Keycloak responded with.</summary>
    public HttpStatusCode Status { get; }

    /// <summary>The raw response body, for logging. Never put this in a response to a caller.</summary>
    public string Body { get; }
}
