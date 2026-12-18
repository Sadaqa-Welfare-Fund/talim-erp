using System.Net;
using Talim.Erp.SharedKernel.Exceptions;

namespace Talim.Erp.Identity.Application.Contracts.Services;

/// <summary>
/// The exact <c>detail</c> texts of the team-member lifecycle contract (deactivate / reactivate / delete, and the
/// inactive guard on assign-role). The frontend shows them verbatim, so they are part of the API.
/// </summary>
public static class UserLifecycleMessages
{
    public const string NotFound = "User not found.";
    public const string Self = "You can't deactivate or delete yourself.";
    public const string SeedAdmin = "Remove this user from the seed admin configuration first.";
    public const string LastAccessManager = "This is the last active member who can manage access.";
    public const string Deleted = "This member was deleted.";
    public const string DeletedCannotReactivate = "This member was deleted and can't be reactivated.";

    public const string DirectoryForbidden =
        "The identity provider refused the change: its service account is missing the manage-users permission. " +
        "Ask an administrator to fix the Keycloak service-account roles.";

    public const string DirectoryFailed = "The identity provider couldn't complete the change. Try again later.";
    public const string ReactivateBeforeAssign = "Reactivate the member before assigning roles.";

    /// <summary>The message for a refused Keycloak call: a 403 names the missing service-account role.</summary>
    public static string ForDirectoryFailure(KeycloakAdminException exception) =>
        exception.Status == HttpStatusCode.Forbidden ? DirectoryForbidden : DirectoryFailed;
}
