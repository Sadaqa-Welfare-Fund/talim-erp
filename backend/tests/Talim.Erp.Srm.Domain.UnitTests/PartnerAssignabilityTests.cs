using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Domain.Partners.Specifications;

namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>
/// The usability gate: a partner may be put on a new project only when it is Active AND approved. Status and
/// approval are independent axes, so each half is covered on its own, and the specification is checked against
/// the same cases so the query and the aggregate cannot drift.
/// </summary>
public sealed class PartnerAssignabilityTests
{
    private static readonly DateTimeOffset Now = PartnerTestData.DefaultNow;

    private static Partner Draft() => PartnerTestData.ValidPartner();

    private static Partner Active() => PartnerTestData.ValidPartner(status: PartnerStatus.Active);

    private static Partner Approved(Partner partner)
    {
        partner.ApproveForNewProjects(Now, Guid.NewGuid(), reason: null);
        return partner;
    }

    public static TheoryData<string, bool> Cases => new()
    {
        { "draft", false },
        { "draft-approved", false },
        { "active", false },
        { "active-approved", true },
        { "active-approved-then-suspended", false },
        { "active-approved-then-revoked", false },
    };

    private static Partner Build(string name) => name switch
    {
        "draft" => Draft(),
        "draft-approved" => Approved(Draft()),
        "active" => Active(),
        "active-approved" => Approved(Active()),
        "active-approved-then-suspended" => Suspend(Approved(Active())),
        "active-approved-then-revoked" => Revoke(Approved(Active())),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    private static Partner Suspend(Partner partner)
    {
        partner.Suspend(Now);
        return partner;
    }

    private static Partner Revoke(Partner partner)
    {
        partner.RevokeApprovalForNewProjects(Now, Guid.NewGuid(), reason: null);
        return partner;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Aggregate_answers_the_gate(string name, bool expected)
    {
        Assert.Equal(expected, Build(name).IsAssignableToNewProjects());
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Specification_matches_the_aggregate(string name, bool expected)
    {
        var partner = Build(name);
        var other = Approved(Active()); // assignable, but a different id — must never match

        var matched = new PartnerAssignableToNewProjectsSpecification(partner.Id)
            .Evaluate([partner, other])
            .ToList();

        Assert.Equal(expected, matched.Count == 1);
        Assert.DoesNotContain(other, matched);
    }
}
