using Mono.Cecil;
using Mono.Cecil.Cil;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Architecture.Tests;

/// <summary>
/// The search projection stays "never behind" only because every SRM write goes through the change tracker, where
/// the capture interceptor sees it. Raw SQL and EF bulk operations bypass the tracker, so they are confined to an
/// allowlist: the search infrastructure itself, the project-code sequence (a non-searchable table) and migrations.
/// A new raw write elsewhere must either move behind the tracker or come with a search rebuild story — which is a
/// decision for review, not something to slip in.
/// <para>
/// Scans IL with Mono.Cecil (the reader NetArchTest is built on): NetArchTest sees type dependencies, not calls.
/// Compiler-generated types (async state machines, lambda closures) are attributed to the type that declares them.
/// </para>
/// </summary>
public sealed class SrmRawWriteGuardTests
{
    private static readonly string[] ForbiddenPrefixes =
    [
        "ExecuteUpdate",
        "ExecuteDelete",
        "ExecuteSql",
        "SqlQuery",
    ];

    private static readonly string[] AllowedNamespacePrefixes =
    [
        "Talim.Erp.Srm.Infrastructure.Search",
        "Talim.Erp.Srm.Infrastructure.Persistence.Migrations",
    ];

    private static readonly string[] AllowedTypes =
    [
        "Talim.Erp.Srm.Infrastructure.Repositories.ProjectCodeSequenceRepository",
    ];

    private static IReadOnlyList<(string Caller, string Callee)> RawCalls()
    {
        var path = typeof(SrmDbContext).Assembly.Location;
        using var module = ModuleDefinition.ReadModule(path);

        var calls = new List<(string Caller, string Callee)>();
        foreach (var type in module.GetTypes())
        {
            foreach (var method in type.Methods.Where(m => m.HasBody))
            {
                foreach (var instruction in method.Body.Instructions)
                {
                    if (instruction.OpCode.Code is not (Code.Call or Code.Callvirt or Code.Ldftn)
                        || instruction.Operand is not MethodReference callee
                        || !callee.DeclaringType.Namespace.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)
                        || !ForbiddenPrefixes.Any(p => callee.Name.StartsWith(p, StringComparison.Ordinal)))
                    {
                        continue;
                    }

                    calls.Add((Outermost(type).FullName, $"{callee.DeclaringType.Name}.{callee.Name}"));
                }
            }
        }

        return calls;
    }

    private static TypeDefinition Outermost(TypeDefinition type)
    {
        while (type.DeclaringType is not null)
        {
            type = type.DeclaringType;
        }

        return type;
    }

    private static bool IsAllowed(string caller) =>
        AllowedTypes.Contains(caller)
        || AllowedNamespacePrefixes.Any(p => caller.StartsWith(p + ".", StringComparison.Ordinal));

    [Theory]
    [InlineData("Talim.Erp.Srm.Infrastructure.Repositories.PartnerRepository", false)]
    [InlineData("Talim.Erp.Srm.Infrastructure.SearchX.Foo", false)]
    [InlineData("Talim.Erp.Srm.Infrastructure.Search", false)]
    [InlineData("Talim.Erp.Srm.Application.Features.Partners.Commands.UpdatePartner.UpdatePartnerCommandHandler", false)]
    [InlineData("Talim.Erp.Srm.Infrastructure.Repositories.ProjectCodeSequenceRepositoryX", false)]
    [InlineData("Talim.Erp.Srm.Infrastructure.Search.SearchProjector", true)]
    [InlineData("Talim.Erp.Srm.Infrastructure.Persistence.Migrations.AddSearchDocuments", true)]
    [InlineData("Talim.Erp.Srm.Infrastructure.Repositories.ProjectCodeSequenceRepository", true)]
    public void Allowlist_flags_every_caller_outside_it(string caller, bool allowed) =>
        Assert.Equal(allowed, IsAllowed(caller));

    [Fact]
    public void Scanner_sees_the_known_raw_calls()
    {
        // Guards the guard: if the scan stopped finding anything (a Cecil or EF rename), the real test would pass
        // vacuously.
        var callers = RawCalls().Select(c => c.Caller).ToHashSet();

        Assert.Contains("Talim.Erp.Srm.Infrastructure.Repositories.ProjectCodeSequenceRepository", callers);
        Assert.Contains(callers, c => c.StartsWith("Talim.Erp.Srm.Infrastructure.Search.", StringComparison.Ordinal));
    }

    [Fact]
    public void Raw_and_bulk_writes_only_in_allowlist()
    {
        var violations = RawCalls()
            .Where(c => !IsAllowed(c.Caller))
            .Select(c => $"{c.Caller} calls {c.Callee}")
            .Distinct()
            .ToList();

        Assert.True(
            violations.Count == 0,
            "Raw SQL / bulk writes bypass the search change capture. Move them behind the change tracker, or "
            + "into the allowlist with a rebuild story:" + Environment.NewLine
            + string.Join(Environment.NewLine, violations));
    }
}
