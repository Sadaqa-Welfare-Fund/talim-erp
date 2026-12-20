using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Domain.Partners.ValueObjects;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Domain.UnitTests;

// The editable profile is applied through focused, full-replace setters. These cover that each setter
// replaces its slice (never appends), that clearing works, and that lifecycle/governance is untouched.
public class PartnerUpdateTests
{
    private static readonly DateTimeOffset Now = PartnerTestData.DefaultNow;

    /// <summary>A partner carrying a full optional profile, so the replace/clear behaviour is observable.</summary>
    private static PartnerAggregate Seeded()
    {
        var partner = PartnerTestData.ValidPartner("Acme Relief", Now);
        partner.SetContactDetails(
            PartnerTestData.ValidEmail(), PartnerTestData.ValidPhone(), PartnerTestData.ValidAddress(), "acme.org");
        partner.SetPartnerType(PartnerTestData.DefaultPartnerTypeId);
        partner.SetAssessmentScore(4.00m, Now);
        partner.SetProgramAreaJudgements(new[]
        {
            ProgramAreaAssignment.Create(Guid.NewGuid(), ProgramAreaRole.RecommendedFor),
        });
        partner.ReplaceBankAccounts(new[] { BankAccount.Create("111", "Acme", "NAB", isOfficial: true) });
        return partner;
    }

    [Fact]
    public void Setters_ReplaceProfileFields()
    {
        var partner = Seeded();
        var health = Guid.NewGuid();
        var governmentAgency = Guid.NewGuid();

        partner.SetPartnerType(governmentAgency);
        partner.SetAssessmentScore(2.00m, Now);
        partner.SetContactDetails(
            EmailAddress.Create("ops@acme.org"), PartnerTestData.ValidPhone(), PartnerTestData.ValidAddress(), null);
        partner.SetProgramAreaJudgements(new[] { ProgramAreaAssignment.Create(health, ProgramAreaRole.RecommendedFor) });

        Assert.Equal(governmentAgency, partner.PartnerTypeId);
        Assert.Equal("ops@acme.org", partner.Email.Value);
        Assert.Equal(RiskLevel.High, partner.RiskLevel);
        Assert.Contains(partner.ProgramAreaJudgements, p => p.ProgramAreaId == health && p.Role == ProgramAreaRole.RecommendedFor);
        Assert.Single(partner.ProgramAreaJudgements);
    }

    [Fact]
    public void Update_ClearsOptionalFields_KeepsRequired()
    {
        var partner = Seeded();

        // The contact core supplied in full; every other optional slice cleared. Email stays because it was
        // given; the address and phone stay because they were given too — clearing them is what the test above
        // covers.
        partner.SetContactDetails(
            PartnerTestData.ValidEmail(), PartnerTestData.ValidPhone(), PartnerTestData.ValidAddress(), null);
        partner.SetPartnerType(PartnerTestData.DefaultPartnerTypeId);
        partner.SetAssessment(null, null);
        partner.SetCountries(null);
        partner.SetProgramAreaJudgements(null);
        partner.ReplaceBankAccounts(null);

        Assert.NotEqual(Guid.Empty, partner.PartnerTypeId);
        Assert.NotNull(partner.Email);
        Assert.NotNull(partner.Address);
        Assert.Null(partner.Website);
        Assert.Empty(partner.ProgramAreaJudgements);
        Assert.Empty(partner.BankAccounts);
    }

    [Fact]
    public void SetContactDetails_RejectsClearingRequiredField()
    {
        var partner = Seeded();

        Assert.ThrowsAny<Exception>(() => partner.SetContactDetails(
            null!, PartnerTestData.ValidPhone(), PartnerTestData.ValidAddress(), null));
    }

    [Fact]
    public void SetContactDetails_AllowsClearingPhoneAndAddress()
    {
        var partner = Seeded();

        partner.SetContactDetails(PartnerTestData.ValidEmail(), null, null, null);

        Assert.Null(partner.Phone);
        Assert.Null(partner.Address);
        // Email is the one part of the contact core that cannot be cleared.
        Assert.NotNull(partner.Email);
    }

    [Fact]
    public void SetPartnerType_RejectsEmptyPartnerType()
    {
        var partner = Seeded();

        Assert.ThrowsAny<Exception>(() => partner.SetPartnerType(Guid.Empty));
    }

    // The profile and the assessment are written by two endpoints, so their setters must not straddle: a setter
    // owning both halves would force each caller to restate the half it does not own.

    [Fact]
    public void SetPartnerType_LeavesRiskLevelUntouched()
    {
        var partner = Seeded();
        partner.SetAssessmentScore(1.00m, Now);

        partner.SetPartnerType(Guid.NewGuid());

        Assert.Equal(RiskLevel.Critical, partner.RiskLevel);
    }

    [Fact]
    public void SetAssessmentScore_LeavesPartnerTypeUntouched()
    {
        var partner = Seeded();
        var partnerTypeId = Guid.NewGuid();
        partner.SetPartnerType(partnerTypeId);

        partner.SetAssessmentScore(2.00m, Now);

        Assert.Equal(partnerTypeId, partner.PartnerTypeId);
    }

    [Fact]
    public void ProfileSetters_LeaveTheAssessmentStanding()
    {
        var partner = Seeded();
        var health = Guid.NewGuid();
        var redFlag = Guid.NewGuid();
        partner.SetAssessmentScore(2.00m, Now);
        partner.SetAssessment("Strong delivery record", new[] { redFlag });
        partner.SetProgramAreaJudgements(new[] { ProgramAreaAssignment.Create(health, ProgramAreaRole.AvoidFor) });

        // Everything the profile endpoint calls, including the clearing ones.
        partner.Rename("Acme Relief International");
        partner.SetContactDetails(
            PartnerTestData.ValidEmail(), PartnerTestData.ValidPhone(), PartnerTestData.ValidAddress(), null);
        partner.SetPartnerType(Guid.NewGuid());
        partner.SetCountries(null);
        partner.SetServedProgramAreas(null);
        partner.ReplaceBankAccounts(null);

        Assert.Equal(RiskLevel.High, partner.RiskLevel);
        Assert.Equal("Strong delivery record", partner.RecommendationSummary);
        Assert.Equal(new[] { redFlag }, partner.RedFlagIds);
        Assert.Single(partner.ProgramAreaJudgements, p => p.ProgramAreaId == health && p.Role == ProgramAreaRole.AvoidFor);
    }

    [Fact]
    public void AssessmentSetters_LeaveTheProfileStanding()
    {
        var partner = Seeded();
        var partnerTypeId = Guid.NewGuid();
        var country = Guid.NewGuid();
        var served = Guid.NewGuid();
        partner.SetPartnerType(partnerTypeId);
        partner.SetCountries(new[] { country });
        partner.SetServedProgramAreas(new[] { served });

        // Everything the compliance endpoint calls, including the clearing ones.
        partner.SetAssessmentScore(1.00m, Now);
        partner.SetAssessment(null, null);
        partner.SetProgramAreaJudgements(null);
        partner.SetDueDiligenceStatus(DueDiligenceStatus.InProgress, Now, null);

        Assert.Equal("Acme Relief", partner.Name);
        Assert.Equal(partnerTypeId, partner.PartnerTypeId);
        Assert.Equal(new[] { country }, partner.CountryIds);
        Assert.Equal(new[] { served }, partner.ServedProgramAreaIds);
        Assert.Single(partner.BankAccounts);
    }

    [Fact]
    public void Setters_LeaveLifecycleAndGovernanceUntouched()
    {
        var partner = Seeded();
        var contactId = Guid.NewGuid();
        partner.Activate(Now);
        partner.ApproveForNewProjects(Now, null, "board approved");
        partner.SignMou(Now, null);
        partner.SetDueDiligenceStatus(DueDiligenceStatus.Approved, Now, null);

        partner.SetPartnerType(Guid.NewGuid());
        partner.SetAssessmentScore(2.00m, Now);

        Assert.Equal(PartnerStatus.Active, partner.Status);
        Assert.True(partner.ApprovedForNewProjects);
        Assert.True(partner.MouSigned);
        Assert.Equal(DueDiligenceStatus.Approved, partner.DueDiligenceStatus);
    }

    [Fact]
    public void Setters_DoNotRegisterDomainEvent()
    {
        var partner = Seeded();
        partner.ClearDomainEvents();

        partner.SetPartnerType(Guid.NewGuid());
        partner.SetAssessment("Solid delivery", null);

        Assert.Empty(partner.DomainEvents);
    }

    /// <summary>
    /// SetAssessmentScore used to belong in the silent list above and no longer does: it moves the derived risk
    /// level, and a band change is an event. The rule the codebase states — a setter taking a nowUtc is a setter
    /// that raises — is what its new signature announces.
    /// </summary>
    [Fact]
    public void SetAssessmentScore_IsNotASilentSetter()
    {
        var partner = Seeded();
        partner.ClearDomainEvents();

        partner.SetAssessmentScore(2.00m, Now);

        Assert.NotEmpty(partner.DomainEvents);
    }
}
