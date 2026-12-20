namespace Talim.Erp.Architecture.Tests;

/// <summary>
/// Fitness function for the rule AGENTS §3 states and nothing enforced: every SRM endpoint declares an
/// authorization gate.
/// <para>
/// <strong>The gap this closes was demonstrated, not guessed.</strong> Deleting the
/// <c>Policies(PermissionPolicy.For(...))</c> line from an endpoint left the entire backend suite green — the
/// architecture, application and domain projects together, over fourteen hundred tests. Nothing failed because
/// nothing looked. The permission tests around a feature assert that its key exists, is its own, and is declared
/// in the module manifest, all of which stay true after the gate is deleted: a manifest entry says a key exists,
/// never that an endpoint demands it. <see cref="Authorization.PermissionKeyConsistencyTests"/> says as much in
/// its own words — <c>Policies(...)</c> calls in <c>Configure()</c> are not reflectable, so it covers
/// <c>[HasPermission]</c> attributes and leaves the rest to convention. This is the test that makes the
/// convention a check.
/// </para>
/// <para>
/// <strong>What it proves, and what it does not.</strong> It reads source text, because SRM has no endpoint test
/// host — the same constraint <see cref="StatisticsEndpointConventionTests"/> works under. So it proves a gate is
/// declared, not that the policy is the right one and not that the wire answers 403. Choosing the wrong key is a
/// review question and the manifest tests cover the key's shape; a gate silently disappearing is the regression
/// that actually happens, through a copied endpoint or a deleted line, and that is what this catches.
/// </para>
/// </summary>
public class EndpointAuthorizationConventionTests
{
    /// <summary>
    /// Below any plausible count for the module, and far above zero. A scan matching nothing passes every
    /// assertion vacuously, which is the failure mode a source-text fitness function has: rename the folder and
    /// the guard turns itself off quietly. There were 112 endpoints when this was written.
    /// </summary>
    private const int MinimumEndpointCount = 100;

    [Fact]
    public void Every_endpoint_declares_an_authorization_gate()
    {
        var endpointsDir = Path.Combine(
            FindRepositoryRoot(), "backend", "Services", "Talim.Erp.Srm", "Api", "Endpoints");

        Assert.True(Directory.Exists(endpointsDir), $"SRM endpoints not found at '{endpointsDir}'.");

        var endpoints = Directory
            .EnumerateFiles(endpointsDir, "*Endpoint.cs", SearchOption.AllDirectories)
            .Select(path => (Path: path, Source: File.ReadAllText(path)))
            .OrderBy(file => file.Path, StringComparer.Ordinal)
            .ToArray();

        Assert.True(
            endpoints.Length >= MinimumEndpointCount,
            $"Found only {endpoints.Length} endpoints under '{endpointsDir}', which is below the {MinimumEndpointCount} "
            + "this guard expects. Either the module shrank dramatically or the scan stopped matching — and a scan "
            + "that matches nothing passes every assertion below without checking anything.");

        // Both forms AGENTS §3 sanctions. `Policies(PermissionPolicy.For(...))` is what FastEndpoints endpoints
        // use here; `[HasPermission]` is the attribute form, reflectable and already checked against the manifest
        // by PermissionKeyConsistencyTests. Either one is a declared gate; neither is the absence of one.
        var ungated = endpoints
            .Where(file => !file.Source.Contains("PermissionPolicy.For(", StringComparison.Ordinal)
                && !file.Source.Contains("[HasPermission(", StringComparison.Ordinal))
            .Select(file => Path.GetRelativePath(endpointsDir, file.Path))
            .ToArray();

        Assert.True(
            ungated.Length == 0,
            "Every SRM endpoint must declare an authorization gate — Policies(PermissionPolicy.For(...)) in "
            + "Configure(), or [HasPermission(...)] on the type. These declare neither, so they are reachable by "
            + "any authenticated caller and no other test will say so:"
            + Environment.NewLine + string.Join(Environment.NewLine, ungated));
    }

    /// <summary>Walks up from the test assembly location until the directory holding the SRM service is found.</summary>
    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "backend", "Services", "Talim.Erp.Srm")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Repository root not found from " + AppContext.BaseDirectory);
    }
}
