namespace Talim.Erp.Architecture.Tests;

/// <summary>
/// Fitness function for the catalogue capability rule "an endpoint maps a failed result to its
/// conventional HTTP status": an id-addressed catalogue endpoint must carry a
/// <c>ResultStatus.NotFound</c> arm, because the parameterless <c>ToProblem()</c> that the default
/// <c>_</c> arm calls is hardcoded to 500. Without the arm, updating a row that does not exist is
/// reported as a server fault — which is exactly what shipped on all eight catalogue update
/// endpoints until PR review caught it.
///
/// This reads source text rather than IL: NetArchTest inspects types and dependencies and cannot see
/// which arms a switch expression has. It is a coarser check than an HTTP assertion — it proves the
/// arm is present, not that the wire status is 404 — but SRM has no endpoint test host, and this
/// catches the regression that actually happened: a new catalogue copied from a skeleton that is
/// missing the arm.
/// </summary>
public class CatalogueEndpointResultMappingTests
{
    // What makes an endpoint id-addressed, and therefore able to receive an id that does not exist.
    // Matching on the route parameter rather than a Get/Update filename prefix keeps the rule honest:
    // GetCataloguesEndpoint is the directory listing and has no id to miss, while a future
    // DeleteXEndpoint would be covered without anyone remembering to extend a list of prefixes.
    private const string IdRouteMarker = "Route<Guid>(\"id\")";

    [Fact]
    public void Id_addressed_catalogue_endpoints_map_NotFound()
    {
        var cataloguesDir = Path.Combine(
            FindRepositoryRoot(),
            "backend", "Services", "Talim.Erp.Srm", "Api", "Endpoints", "Catalogues");

        Assert.True(Directory.Exists(cataloguesDir), $"Catalogue endpoints not found at '{cataloguesDir}'.");

        var endpoints = Directory
            .EnumerateFiles(cataloguesDir, "*Endpoint.cs", SearchOption.AllDirectories)
            .Select(path => (Path: path, Source: File.ReadAllText(path)))
            .Where(file => file.Source.Contains(IdRouteMarker, StringComparison.Ordinal))
            .OrderBy(file => file.Path, StringComparer.Ordinal)
            .ToArray();

        // A scan that matches nothing must fail rather than pass vacuously: a folder rename, or a
        // change in how the id is read off the route, would otherwise turn this guard off silently.
        Assert.NotEmpty(endpoints);

        var missing = endpoints
            .Where(file => !file.Source.Contains("ResultStatus.NotFound", StringComparison.Ordinal))
            .Select(file => Path.GetRelativePath(cataloguesDir, file.Path))
            .ToArray();

        Assert.True(
            missing.Length == 0,
            "These id-addressed catalogue endpoints answer 500 instead of 404 for an unknown id — add "
            + "'ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),' after the Ok arm:"
            + Environment.NewLine
            + string.Join(Environment.NewLine, missing));
    }

    /// <summary>
    /// Walks up from the test assembly location until the directory holding the SRM service is found.
    /// Keeps the test independent of how deep under bin/ the runner places the assembly.
    /// </summary>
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

        throw new DirectoryNotFoundException(
            $"Could not locate the repository root by walking up from '{AppContext.BaseDirectory}'.");
    }
}
