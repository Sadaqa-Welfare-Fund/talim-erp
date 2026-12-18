using Talim.Erp.Identity.Abstractions.Authorization;

namespace Talim.Erp.Srm.Infrastructure.Authorization;

/// <summary>
/// Declares every permission key the SRM module enforces. The reconciler seeds these as IsSystem
/// records so they survive across deployments and cannot be deleted through the admin API.
/// </summary>
public sealed class SrmPermissionManifest : IModulePermissionManifest
{
  public string ModuleKey => "srm";

  public IReadOnlyCollection<PermissionDefinition> Permissions =>
  [
    new(SrmPermissions.Access, "Access the SRM module"),
    new(SrmPermissions.Partners.Read, "View partners"),
    new(SrmPermissions.Partners.Manage, "Create and manage partners"),
    new(SrmPermissions.Contacts.Read, "View contacts"),
    new(SrmPermissions.Contacts.Manage, "Create and manage contacts"),
    new(SrmPermissions.Catalogues.Read, "View SRM catalogues"),
    new(SrmPermissions.Catalogues.Manage, "Create and manage SRM catalogues"),
    new(SrmPermissions.Campaigns.Read, "View campaigns"),
    new(SrmPermissions.Campaigns.Manage, "Create and manage campaigns"),
    new(SrmPermissions.Projects.Read, "View projects"),
    new(SrmPermissions.Projects.Manage, "Create and manage projects"),
    new(SrmPermissions.Tasks.Read, "View tasks"),
    new(SrmPermissions.Tasks.Manage, "Create and manage tasks"),
    new(SrmPermissions.Notes.Read, "View notes"),
    new(SrmPermissions.Notes.Manage, "Write and retract notes"),
    new(SrmPermissions.Documents.Read, "View and download documents"),
    new(SrmPermissions.Documents.Manage, "Upload, edit and remove documents"),
    new(SrmPermissions.Interactions.Read, "View the system-wide interaction history"),
  ];
}
