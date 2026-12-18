using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Domain.Partners.Events;
using Talim.Erp.Srm.Domain.Partners.ValueObjects;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Domain.UnitTests;

public class PartnerTests
{
    private static readonly DateTimeOffset Now = PartnerTestData.DefaultNow;

    private static PartnerAggregate Valid(string name = "Acme Relief", PartnerStatus? status = null) =>
        PartnerTestData.ValidPartner(name, Now, status);

    [Fact]
    public void Create_InitializesDraftDefaults()
    {
        var partner = Valid();

        Assert.NotEqual(Guid.Empty, partner.Id);
        Assert.Equal("Acme Relief", partner.Name);
        Assert.Equal(PartnerTestData.DefaultPartnerTypeId, partner.PartnerTypeId);
        Assert.Equal(PartnerStatus.Draft, partner.Status);
        Assert.Equal(DueDiligenceStatus.NotStarted, partner.DueDiligenceStatus);
        Assert.False(partner.MouSigned);
        Assert.False(partner.ApprovedForNewProjects);
        // A partner always carries a risk level, and a brand-new one carries Unassessed: the level is derived
        // from the assessment score, and this partner has none yet.
        Assert.Equal(RiskLevel.Unassessed, partner.RiskLevel);
        Assert.Null(partner.AssessmentScore);
    }

    [Fact]
    public void Create_TrimsName()
    {
        var partner = Valid("  Acme  ");
        Assert.Equal("Acme", partner.Name);
    }

    [Fact]
    public void Create_DefaultsToDraft_WhenStatusOmitted()
    {
        Assert.Equal(PartnerStatus.Draft, Valid("Acme").Status);
    }

    [Fact]
    public void Create_BornActive_WhenActiveRequested()
    {
        Assert.Equal(PartnerStatus.Active, Valid("Acme", PartnerStatus.Active).Status);
    }

    [Theory]
    [MemberData(nameof(NonBirthStatuses))]
    public void Create_RejectsNonBirthStatus(PartnerStatus status)
    {
        Assert.ThrowsAny<Exception>(() => Valid("Acme", status));
    }

    public static IEnumerable<object[]> NonBirthStatuses() =>
        [[PartnerStatus.Suspended], [PartnerStatus.Archived]];

    [Fact]
    public void Create_RejectsMissingRequiredCore()
    {
        Assert.ThrowsAny<Exception>(() => PartnerAggregate.Create(
            "Acme", Now, PartnerTestData.DefaultPartnerTypeId,
            null!, PartnerTestData.ValidPhone(), PartnerTestData.ValidAddress()));
    }

    [Fact]
    public void Create_RejectsMissingPartnerType()
    {
        Assert.ThrowsAny<Exception>(() => PartnerAggregate.Create(
            "Acme", Now, Guid.Empty,
            PartnerTestData.ValidEmail(), PartnerTestData.ValidPhone(), PartnerTestData.ValidAddress()));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_RejectsBlankName(string name)
    {
        Assert.Throws<ArgumentException>(() => Valid(name));
    }

    [Fact]
    public void Create_WithoutPhoneOrAddress_IsAccepted()
    {
        var partner = PartnerAggregate.Create(
            "Acme Relief", Now, PartnerTestData.DefaultPartnerTypeId, PartnerTestData.ValidEmail(), null, null);

        Assert.Null(partner.Phone);
        Assert.Null(partner.Address);
        Assert.Equal("Acme Relief", partner.Name);
    }

    [Fact]
    public void Create_WithoutPhoneOrAddress_StillRaisesCreated()
    {
        var partner = PartnerAggregate.Create(
            "Acme Relief", Now, PartnerTestData.DefaultPartnerTypeId, PartnerTestData.ValidEmail(), null, null);

        Assert.Contains(partner.DomainEvents, e => e is PartnerCreatedDomainEvent);
    }

    [Fact]
    public void Create_RegistersDomainEvent()
    {
        var partner = Valid("Acme");

        var evt = Assert.Single(partner.DomainEvents);
        var created = Assert.IsType<PartnerCreatedDomainEvent>(evt);
        Assert.Equal(partner.Id, created.PartnerId);
        Assert.Equal(Now, created.OccurredOnUtc);
    }

    [Fact]
    public void SetContactDetails_AssignsContactValueObjects()
    {
        var partner = Valid("Acme");

        partner.SetContactDetails(
            EmailAddress.Create("hi@acme.org"),
            PhoneNumber.Create("+61 400 000 000"),
            PartnerTestData.ValidAddress(),
            "acme.org");

        Assert.Equal("hi@acme.org", partner.Email.Value);
        Assert.Equal("+61 400 000 000", partner.Phone!.Value);
        Assert.Equal("acme.org", partner.Website);
    }

    [Fact]
    public void ApproveForNewProjects_TogglesGate()
    {
        var partner = Valid("Acme");

        partner.ApproveForNewProjects(Now, null, null);
        Assert.True(partner.ApprovedForNewProjects);

        partner.RevokeApprovalForNewProjects(Now, null, null);
        Assert.False(partner.ApprovedForNewProjects);
    }

    [Fact]
    public void SetProgramAreaJudgements_AssignsRoles()
    {
        var education = Guid.NewGuid();
        var health = Guid.NewGuid();
        var emergency = Guid.NewGuid();
        var partner = Valid("Acme");

        partner.SetAssessment("Strong in education", null);
        partner.SetProgramAreaJudgements(new[]
        {
            ProgramAreaAssignment.Create(education, ProgramAreaRole.RecommendedFor),
            ProgramAreaAssignment.Create(health, ProgramAreaRole.CautionFor),
            ProgramAreaAssignment.Create(emergency, ProgramAreaRole.AvoidFor),
        });

        Assert.Equal("Strong in education", partner.RecommendationSummary);
        Assert.Contains(partner.ProgramAreaJudgements, p => p.ProgramAreaId == education && p.Role == ProgramAreaRole.RecommendedFor);
        Assert.Contains(partner.ProgramAreaJudgements, p => p.ProgramAreaId == health && p.Role == ProgramAreaRole.CautionFor);
        Assert.Contains(partner.ProgramAreaJudgements, p => p.ProgramAreaId == emergency && p.Role == ProgramAreaRole.AvoidFor);
    }

    [Fact]
    public void ProgramAreaJudgements_ExposesValues_NotTheLinkEntity()
    {
        var education = Guid.NewGuid();
        var partner = Valid("Acme");

        partner.SetProgramAreaJudgements(new[] { ProgramAreaAssignment.Create(education, ProgramAreaRole.RecommendedFor) });

        // Matching by an equal-but-distinct instance only works because the accessor projects the value: the
        // PartnerProgramArea link entity has reference equality and would never match here. This is what keeps
        // program areas symmetric with CountryIds — value in, value out, link invisible.
        Assert.Contains(
            ProgramAreaAssignment.Create(education, ProgramAreaRole.RecommendedFor), partner.ProgramAreaJudgements);
    }

    [Fact]
    public void SetProgramAreaJudgements_DeduplicatesByIdAndRole()
    {
        var education = Guid.NewGuid();
        var health = Guid.NewGuid();
        var partner = Valid("Acme");

        partner.SetProgramAreaJudgements(new[]
        {
            ProgramAreaAssignment.Create(education, ProgramAreaRole.RecommendedFor),
            ProgramAreaAssignment.Create(education, ProgramAreaRole.RecommendedFor),
            ProgramAreaAssignment.Create(health, ProgramAreaRole.RecommendedFor),
        });

        Assert.Equal(2, partner.ProgramAreaJudgements.Count);
    }

    [Fact]
    public void ReplacingServedAreas_LeavesJudgementsStanding()
    {
        var education = Guid.NewGuid();
        var health = Guid.NewGuid();
        var partner = Valid("Acme");

        partner.SetServedProgramAreas(new[] { education });
        partner.SetProgramAreaJudgements(new[] { ProgramAreaAssignment.Create(education, ProgramAreaRole.AvoidFor) });

        // The whole point of the split: what the partner claims and what we make of it are separate statements,
        // and replacing one must not erase the other.
        partner.SetServedProgramAreas(new[] { health });

        Assert.Equal(new[] { health }, partner.ServedProgramAreaIds);
        Assert.Contains(
            ProgramAreaAssignment.Create(education, ProgramAreaRole.AvoidFor), partner.ProgramAreaJudgements);
    }

    [Fact]
    public void ReplacingJudgements_LeavesServedAreasStanding()
    {
        var education = Guid.NewGuid();
        var health = Guid.NewGuid();
        var partner = Valid("Acme");

        partner.SetServedProgramAreas(new[] { education, health });
        partner.SetProgramAreaJudgements(new[] { ProgramAreaAssignment.Create(education, ProgramAreaRole.RecommendedFor) });

        partner.SetProgramAreaJudgements(new[] { ProgramAreaAssignment.Create(health, ProgramAreaRole.CautionFor) });

        Assert.Equal(new[] { education, health }, partner.ServedProgramAreaIds);
        Assert.Equal(
            new[] { ProgramAreaAssignment.Create(health, ProgramAreaRole.CautionFor) }, partner.ProgramAreaJudgements);
    }

    [Fact]
    public void ClearingJudgements_DoesNotClearServedAreas()
    {
        var education = Guid.NewGuid();
        var partner = Valid("Acme");

        partner.SetServedProgramAreas(new[] { education });
        partner.SetProgramAreaJudgements(new[] { ProgramAreaAssignment.Create(education, ProgramAreaRole.AvoidFor) });

        partner.SetProgramAreaJudgements(null);

        Assert.Empty(partner.ProgramAreaJudgements);
        Assert.Equal(new[] { education }, partner.ServedProgramAreaIds);
    }

    [Fact]
    public void ClearingServedAreas_DoesNotClearJudgements()
    {
        var education = Guid.NewGuid();
        var partner = Valid("Acme");

        partner.SetServedProgramAreas(new[] { education });
        partner.SetProgramAreaJudgements(new[] { ProgramAreaAssignment.Create(education, ProgramAreaRole.AvoidFor) });

        partner.SetServedProgramAreas(null);

        Assert.Empty(partner.ServedProgramAreaIds);
        Assert.Single(partner.ProgramAreaJudgements);
    }

    [Fact]
    public void SetProgramAreaJudgements_RejectsServes()
    {
        var partner = Valid("Acme");

        // Serves is the partner's own claim, not our judgement. The validator rejects this with a 400 first;
        // this guard is what keeps the invariant true for a caller that skips the pipeline.
        Assert.ThrowsAny<Exception>(() => partner.SetProgramAreaJudgements(
            new[] { ProgramAreaAssignment.Create(Guid.NewGuid(), ProgramAreaRole.Serves) }));
    }

    [Fact]
    public void SetProgramAreaJudgements_AcceptsContradictoryJudgements()
    {
        var education = Guid.NewGuid();
        var partner = Valid("Acme");

        // Recommended and Caution on the same area is a contradiction the domain deliberately does not police.
        partner.SetProgramAreaJudgements(new[]
        {
            ProgramAreaAssignment.Create(education, ProgramAreaRole.RecommendedFor),
            ProgramAreaAssignment.Create(education, ProgramAreaRole.CautionFor),
        });

        Assert.Equal(2, partner.ProgramAreaJudgements.Count);
    }

    [Fact]
    public void SetServedProgramAreas_DeduplicatesAndDropsEmpty()
    {
        var education = Guid.NewGuid();
        var partner = Valid("Acme");

        partner.SetServedProgramAreas(new[] { education, education, Guid.Empty });

        Assert.Equal(new[] { education }, partner.ServedProgramAreaIds);
    }

    /// <summary>Languages used to be replaced here alongside countries. They are no longer settable at all —
    /// a partner's languages are derived from its active contacts (`partner-spoken-languages`) — so the pair
    /// this test once covered is now one half.</summary>
    [Fact]
    public void SetCountries_ReplacesInFull()
    {
        var au = Guid.NewGuid();
        var ke = Guid.NewGuid();
        var partner = Valid("Acme");

        partner.SetCountries(new[] { au, ke, au });

        Assert.Equal(new[] { au, ke }, partner.CountryIds);

        partner.SetCountries(new[] { ke });
        Assert.Equal(new[] { ke }, partner.CountryIds);
    }

    [Fact]
    public void ReplaceBankAccounts_KeepsSingleOfficial_WhenTwoOfficialProvided()
    {
        var partner = Valid("Acme");

        partner.ReplaceBankAccounts(new[]
        {
            BankAccount.Create("111", "Acme", "NAB", isOfficial: true),
            BankAccount.Create("222", "Acme", "CBA", isOfficial: true),
        });

        Assert.Equal(2, partner.BankAccounts.Count);
        Assert.Single(partner.BankAccounts, a => a.IsOfficial);
        Assert.Equal("222", partner.BankAccounts.Single(a => a.IsOfficial).AccountNo);
    }

    [Fact]
    public void AddBankAccount_KeepsSingleOfficial_WhenSecondOfficialAdded()
    {
        var partner = Valid("Acme");
        partner.AddBankAccount(BankAccount.Create("111", "Acme", "NAB", isOfficial: true));
        partner.AddBankAccount(BankAccount.Create("222", "Acme", "CBA", isOfficial: true));

        Assert.Equal(2, partner.BankAccounts.Count);
        Assert.Single(partner.BankAccounts, a => a.IsOfficial);
        Assert.Equal("222", partner.BankAccounts.Single(a => a.IsOfficial).AccountNo);
    }

    [Fact]
    public void AddBankAccount_NonOfficial_DoesNotAffectExistingOfficial()
    {
        var partner = Valid("Acme");
        partner.AddBankAccount(BankAccount.Create("111", "Acme", "NAB", isOfficial: true));
        partner.AddBankAccount(BankAccount.Create("222", "Acme", "CBA", isOfficial: false));

        Assert.Equal("111", partner.BankAccounts.Single(a => a.IsOfficial).AccountNo);
    }
}
