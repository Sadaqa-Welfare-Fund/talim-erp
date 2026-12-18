using Talim.Erp.Srm.Infrastructure.Authorization;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The feed's permission model, which is the part of this feature most likely to be loosened by accident.
/// <para>
/// The feed aggregates rows describing records a caller may not be entitled to open, so it is gated by an
/// auditing right rather than by any resource read. The direction matters: starting narrow and widening later
/// is additive, while starting wide and narrowing later takes away access people already had. These tests pin
/// the narrow end so widening has to be a deliberate edit.
/// </para>
/// <para>
/// <strong>What is asserted here, and what is not.</strong> A FastEndpoints <c>Policies(...)</c> call happens
/// inside <c>Configure()</c> at runtime and is not statically reflectable — AGENTS §3 says so and makes the
/// module manifest the convention that covers it, which <c>PermissionKeyConsistencyTests</c> enforces across
/// every module. So these tests assert the two things that are actually assertable and that a loosening would
/// have to break: the key exists as its own declared permission, and it is not any resource key wearing a
/// different name.
/// </para>
/// </summary>
public class InteractionFeedPermissionTests
{
    /// <summary>Every permission this module declares apart from the feed's own.</summary>
    private static readonly string[] ResourcePermissions =
    [
        SrmPermissions.Access,
        SrmPermissions.Partners.Read, SrmPermissions.Partners.Manage,
        SrmPermissions.Contacts.Read, SrmPermissions.Contacts.Manage,
        SrmPermissions.Campaigns.Read, SrmPermissions.Campaigns.Manage,
        SrmPermissions.Projects.Read, SrmPermissions.Projects.Manage,
        SrmPermissions.Tasks.Read, SrmPermissions.Tasks.Manage,
        SrmPermissions.Notes.Read, SrmPermissions.Notes.Manage,
        SrmPermissions.Documents.Read, SrmPermissions.Documents.Manage,
        SrmPermissions.Catalogues.Read, SrmPermissions.Catalogues.Manage,
    ];

    /// <summary>
    /// Holding every per-resource permission must not amount to holding the feed's. The endpoint declares one
    /// policy, so the only way a resource permission could grant it is by being the same key — which this
    /// forbids. A future refactor that "simplified" the feed onto, say, <c>srm.access</c> fails here.
    /// </summary>
    [Fact]
    public void The_feed_permission_is_none_of_the_resource_permissions()
    {
        Assert.DoesNotContain(SrmPermissions.Interactions.Read, ResourcePermissions);
    }

    /// <summary>Declared in the manifest, which is what seeds it as a system permission and what
    /// <c>PermissionKeyConsistencyTests</c> checks the endpoint's runtime policy against.</summary>
    [Fact]
    public void The_feed_permission_is_declared_in_the_module_manifest()
    {
        var manifest = new SrmPermissionManifest();

        Assert.Contains(manifest.Permissions, p => p.Key == SrmPermissions.Interactions.Read);
    }

    /// <summary>The literal is pinned because it is a wire contract: it is what an administrator grants and what
    /// the reconciler seeds. Well-formedness against the key regex is asserted for every module's keys at once by
    /// <c>PermissionKeyConsistencyTests</c>, which lives where the pattern does.</summary>
    [Fact]
    public void The_feed_permission_key_is_the_documented_literal()
    {
        Assert.Equal("srm:interactions.read", SrmPermissions.Interactions.Read);
    }

    /// <summary>
    /// The action catalogue reuses the feed's key rather than introducing one of its own: knowing which acts the
    /// system records is knowing what it records, so a second key would be a second grant to administer for the
    /// same knowledge.
    /// <para>
    /// Asserted as "the interactions surface declares exactly one key" — the same reflection the manage test
    /// below performs, stated separately because it is a different claim about a different endpoint.
    /// </para>
    /// </summary>
    [Fact]
    public void The_action_catalogue_introduces_no_second_permission()
    {
        var declared = new SrmPermissionManifest().Permissions
            .Where(p => p.Key.StartsWith("srm:interactions.", StringComparison.Ordinal))
            .Select(p => p.Key)
            .ToList();

        Assert.Equal([SrmPermissions.Interactions.Read], declared);
    }

    /// <summary>Read-only by construction: the feed writes nothing and owns no rows, so there is nothing for a
    /// manage key to permit. One appearing means the feed grew a write nobody discussed.</summary>
    [Fact]
    public void The_feed_declares_no_manage_permission()
    {
        var keys = typeof(SrmPermissions.Interactions)
            .GetFields()
            .Select(f => f.GetRawConstantValue() as string)
            .ToList();

        Assert.Equal([SrmPermissions.Interactions.Read], keys);
    }
}
