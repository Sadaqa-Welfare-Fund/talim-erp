using Ardalis.SmartEnum;
using Talim.Erp.SharedKernel.Catalogues;
using Talim.Erp.Srm.Infrastructure.Authorization;

namespace Talim.Erp.Srm.Application.Common;

/// <summary>
/// The SRM modules a cross-module read can address, each paired with the permission that decides whether a
/// caller sees it. Named after the modules rather than after any one reader, because two now share it: the
/// overview composes their statistics and the interaction feed composes their activity.
/// <para>
/// The name is the wire contract twice over: it is what a caller passes to <c>?modules=</c> and it is the key the
/// response carries back, so nothing is translated in either direction — the same property the catalogue
/// directory relies on for its <c>?types=</c>.
/// </para>
/// <para>
/// Pairing the permission here rather than in the endpoint keeps one list to maintain. A module added without a
/// read permission beside it would be a module anybody with <c>srm.access</c> could see, and this shape makes
/// that omission impossible rather than merely unlikely. It is also the seam a per-row permission filter would
/// read, the day the feed grows one.
/// </para>
/// <para>
/// It sits under <c>Application/Common</c> and not in either reader's folder: it stopped being one slice's type
/// the moment a second slice addressed the same set, and a slice reaching into another's folder for it is the
/// thing that placement exists to prevent.
/// </para>
/// </summary>
public sealed class SrmModule : SmartEnum<SrmModule>, ICatalogue
{
    public static readonly SrmModule Campaigns =
        new(nameof(Campaigns), "Campaigns", 1, SrmPermissions.Campaigns.Read);

    public static readonly SrmModule Partners =
        new(nameof(Partners), "Partners", 2, SrmPermissions.Partners.Read);

    public static readonly SrmModule Contacts =
        new(nameof(Contacts), "Contacts", 3, SrmPermissions.Contacts.Read);

    public static readonly SrmModule Projects =
        new(nameof(Projects), "Projects", 4, SrmPermissions.Projects.Read);

    public static readonly SrmModule Tasks =
        new(nameof(Tasks), "Tasks", 5, SrmPermissions.Tasks.Read);

    public static readonly SrmModule Notes =
        new(nameof(Notes), "Notes", 6, SrmPermissions.Notes.Read);

    public static readonly SrmModule Documents =
        new(nameof(Documents), "Documents", 7, SrmPermissions.Documents.Read);

    private SrmModule(string name, string displayName, int value, string readPermission) : base(name, value)
    {
        DisplayName = displayName;
        ReadPermission = readPermission;
    }

    public string Id => Name;

    public string DisplayName { get; }

    /// <summary>The permission a caller needs before this module's member appears. <c>srm.access</c> opens the
    /// endpoint; this decides the contents.</summary>
    public string ReadPermission { get; }
}
