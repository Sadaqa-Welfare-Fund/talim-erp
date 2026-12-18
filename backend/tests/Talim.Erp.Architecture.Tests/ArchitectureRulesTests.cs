using System.Reflection;
using Talim.Erp.SharedKernel.Common;
using Talim.Erp.SharedKernel.Events;
using Mediator;
using NetArchTest.Rules;
using Talim.Erp.Srm.Domain.Partners.Aggregates;

namespace Talim.Erp.Architecture.Tests;

/// <summary>
/// Fitness functions that turn the golden rules in <c>AGENTS.md</c> into deterministic, fast-failing tests.
/// These are the guardrails an AI agent (or a human) hits at build/test time instead of only in code review:
/// domain purity, module isolation, and layer/naming conventions. When a rule legitimately changes, update
/// the rule here in the same change — the test IS the architecture contract.
/// </summary>
public class ArchitectureRulesTests
{
    private static readonly Assembly SharedKernel = typeof(Entity).Assembly;
    private static readonly Assembly Identity =
        typeof(Talim.Erp.Identity.Domain.Aggregates.User.User).Assembly;
    private static readonly Assembly IdentityAbstractions =
        typeof(Talim.Erp.Identity.Abstractions.Authorization.ICurrentUserPermissions).Assembly;
    private static readonly Assembly Notifications =
        typeof(Talim.Erp.Notifications.Domain.Aggregates.Notification).Assembly;
    private static readonly Assembly Partner =
        typeof(Partner).Assembly;

    private const string IdentityRoot = "Talim.Erp.Identity";
    private const string NotificationsRoot = "Talim.Erp.Notifications";
    private const string PartnerRoot = "Talim.Erp.Srm";

    // Infrastructure concerns that must never leak into a Domain layer.
    private static readonly string[] InfrastructureDependencies =
    [
        "Microsoft.EntityFrameworkCore",
        "Microsoft.AspNetCore",
        "Npgsql",
        "FastEndpoints",
        "Wolverine",
        "Quartz",
        "MailKit",
        "Azure.Storage",
    ];

    [Theory]
    [InlineData(IdentityRoot)]
    [InlineData(NotificationsRoot)]
    [InlineData(PartnerRoot)]
    public void Domain_layer_has_no_infrastructure_dependencies(string moduleRoot)
    {
        var assembly = moduleRoot switch
        {
            IdentityRoot => Identity,
            NotificationsRoot => Notifications,
            PartnerRoot => Partner,
            _ => throw new ArgumentOutOfRangeException(nameof(moduleRoot), moduleRoot, "Unknown module root"),
        };

        var result = Types.InAssembly(assembly)
            .That().ResideInNamespaceStartingWith($"{moduleRoot}.Domain")
            .ShouldNot().HaveDependencyOnAny(InfrastructureDependencies)
            .GetResult();

        AssertSuccess(result, $"{moduleRoot}.Domain must not depend on infrastructure");
    }

    [Fact]
    public void Identity_module_does_not_depend_on_Notifications_internals()
    {
        var result = Types.InAssembly(Identity)
            .ShouldNot()
            .HaveDependencyOnAny(
                $"{NotificationsRoot}.Application",
                $"{NotificationsRoot}.Infrastructure",
                $"{NotificationsRoot}.Domain")
            .GetResult();

        // Cross-module contact is allowed only through the *.Contracts integration-event library.
        AssertSuccess(result, "Identity must reach Notifications only via Notifications.Contracts");
    }

    /// <summary>
    /// The SRM half of the rule the two tests above already state for Identity.
    ///
    /// <para>
    /// It was missing until SRM gained its first reference to <c>Notifications.Contracts</c>, and its absence
    /// was the familiar shape: the rule was written in <c>AGENTS.md</c>, enforced at runtime by
    /// <c>TransactionBehavior</c> (which throws when a command or a domain-event handler dirties a second
    /// module's <c>DbContext</c>), and checked by nothing at compile time for this module. Identity had the
    /// test; SRM had the same rule and no test. A reference to <c>Talim.Erp.Notifications</c> itself would have
    /// built cleanly, and the failure would have arrived as an exception at request time.
    /// </para>
    /// </summary>
    [Fact]
    public void Srm_module_does_not_depend_on_Notifications_internals()
    {
        var result = Types.InAssembly(Partner)
            .ShouldNot()
            .HaveDependencyOnAny(
                $"{NotificationsRoot}.Application",
                $"{NotificationsRoot}.Infrastructure",
                $"{NotificationsRoot}.Domain")
            .GetResult();

        // Cross-module contact is allowed only through the *.Contracts integration-event library.
        AssertSuccess(result, "SRM must reach Notifications only via Notifications.Contracts");
    }

    [Fact]
    public void Notifications_module_does_not_depend_on_Identity_internals()
    {
        var result = Types.InAssembly(Notifications)
            .ShouldNot()
            .HaveDependencyOnAny(
                $"{IdentityRoot}.Application",
                $"{IdentityRoot}.Infrastructure",
                $"{IdentityRoot}.Domain")
            .GetResult();

        AssertSuccess(result, "Notifications must reach Identity only via shared abstractions/contracts");
    }

    [Theory]
    [InlineData(IdentityRoot)]
    [InlineData(NotificationsRoot)]
    public void Mediator_handlers_live_in_the_Application_layer(string moduleRoot)
    {
        var assembly = moduleRoot == IdentityRoot ? Identity : Notifications;

        var result = Types.InAssembly(assembly)
            .That().ImplementInterface(typeof(IRequestHandler<,>))
            .Should().ResideInNamespaceStartingWith($"{moduleRoot}.Application")
            .GetResult();

        AssertSuccess(result, "Mediator request handlers belong in the Application layer");
    }

    [Theory]
    [InlineData(IdentityRoot)]
    [InlineData(NotificationsRoot)]
    public void Aggregate_roots_live_in_the_Domain_layer(string moduleRoot)
    {
        var assembly = moduleRoot == IdentityRoot ? Identity : Notifications;

        var result = Types.InAssembly(assembly)
            .That().ImplementInterface(typeof(IAggregateRoot))
            .Should().ResideInNamespaceStartingWith($"{moduleRoot}.Domain")
            .GetResult();

        AssertSuccess(result, "Aggregate roots belong in the Domain layer");
    }

    [Fact]
    public void Domain_events_are_sealed()
    {
        foreach (var assembly in new[] { SharedKernel, Identity, Notifications })
        {
            var result = Types.InAssembly(assembly)
                .That().Inherit(typeof(DomainEventBase))
                .Should().BeSealed()
                .GetResult();

            AssertSuccess(result, $"Domain events in {assembly.GetName().Name} must be sealed");
        }
    }

    [Fact]
    public void Identity_Abstractions_has_no_dependency_on_Identity_Infrastructure()
    {
        // Identity.Abstractions is the contract library consumed by every module and the gateway.
        // It must never import implementation details from the Identity module's Infrastructure layer,
        // keeping the abstraction boundary clean (see ADR-0008).
        var result = Types.InAssembly(IdentityAbstractions)
            .ShouldNot()
            .HaveDependencyOnAny($"{IdentityRoot}.Infrastructure")
            .GetResult();

        AssertSuccess(result, "Identity.Abstractions must not depend on Identity.Infrastructure");
    }

    [Fact]
    public void Identity_Domain_has_no_dependency_on_Identity_Abstractions()
    {
        var result = Types.InAssembly(Identity)
            .That().ResideInNamespaceStartingWith($"{IdentityRoot}.Domain")
            .ShouldNot().HaveDependencyOnAny($"{IdentityRoot}.Abstractions")
            .GetResult();
        AssertSuccess(result, "Identity.Domain must not depend on Identity.Abstractions");
    }

    private static void AssertSuccess(TestResult result, string because)
    {
        Assert.True(
            result.IsSuccessful,
            $"{because}. Offending types: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }
}
