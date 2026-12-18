namespace Talim.Erp.Architecture.Tests;

/// <summary>
/// Fitness function for the `statistics-api` rules that a compiler cannot enforce: a module's statistics endpoint
/// is gated by that module's read permission, sits on its module's <c>Statistics</c> route constant, and reads
/// nothing off the request.
/// <para>
/// It reads source text because SRM has no endpoint test host — the same constraint
/// <see cref="CatalogueEndpointResultMappingTests"/> works under. That makes it coarser than an HTTP assertion:
/// it proves the policy is declared, not that the wire answers 403. What it does catch is the regression that
/// will actually happen — the next module's statistics endpoint copied from this one with the policy line edited
/// out, or a filter parameter added because the list had one.
/// </para>
/// </summary>
public class StatisticsEndpointConventionTests
{
    [Fact]
    public void Statistics_endpoints_are_gated_by_a_read_permission_and_read_nothing_off_the_request()
    {
        var endpointsDir = Path.Combine(
            FindRepositoryRoot(), "backend", "Services", "Talim.Erp.Srm", "Api", "Endpoints");

        Assert.True(Directory.Exists(endpointsDir), $"SRM endpoints not found at '{endpointsDir}'.");

        var endpoints = Directory
            .EnumerateFiles(endpointsDir, "*StatisticsEndpoint.cs", SearchOption.AllDirectories)
            .Select(path => (Path: path, Source: File.ReadAllText(path)))
            .OrderBy(file => file.Path, StringComparer.Ordinal)
            .ToArray();

        // A scan that matches nothing must fail rather than pass vacuously: a rename would otherwise turn this
        // guard off silently.
        Assert.NotEmpty(endpoints);

        var ungated = endpoints
            .Where(file => !file.Source.Contains("PermissionPolicy.For(", StringComparison.Ordinal)
                || !file.Source.Contains(".Read))", StringComparison.Ordinal))
            .Select(file => Path.GetRelativePath(endpointsDir, file.Path))
            .ToArray();

        Assert.True(
            ungated.Length == 0,
            "Statistics endpoints must be gated by their module's read permission — "
            + "Policies(PermissionPolicy.For(SrmPermissions.<Module>.Read)):"
            + Environment.NewLine + string.Join(Environment.NewLine, ungated));

        var offRoute = endpoints
            .Where(file => !file.Source.Contains("ApiRoutes.Statistics", StringComparison.Ordinal))
            .Select(file => Path.GetRelativePath(endpointsDir, file.Path))
            .ToArray();

        Assert.True(
            offRoute.Length == 0,
            "Statistics endpoints must sit on their module's Statistics route constant:"
            + Environment.NewLine + string.Join(Environment.NewLine, offRoute));

        // Statistics describes the module's whole set and takes no parameters — no filters, no paging, no sort.
        // Reading anything off the request is how that erodes: a filter added here would make the counts
        // describe something no other caller asked about, silently, and would break the invariant that every
        // breakdown sums to the total.
        var readsInput = endpoints
            .Where(file => file.Source.Contains("Query<", StringComparison.Ordinal)
                || file.Source.Contains("Route<", StringComparison.Ordinal)
                || file.Source.Contains("DateOnlyQueryBinder", StringComparison.Ordinal))
            .Select(file => Path.GetRelativePath(endpointsDir, file.Path))
            .ToArray();

        Assert.True(
            readsInput.Length == 0,
            "Statistics endpoints take no parameters — they describe the module's whole set, so nothing is read "
            + "off the request:"
            + Environment.NewLine + string.Join(Environment.NewLine, readsInput));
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
