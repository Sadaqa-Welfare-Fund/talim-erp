using Talim.Erp.SharedKernel.Identity;
using Ardalis.Result;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Application.Features.Partners.Commands.UpdatePartnerCompliance;
using Talim.Erp.Srm.Domain.Partners.Enums;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>The compliance surface: the assessment, full-replace. Approval and MoU are acts and stay on their
/// own endpoints (see PartnerGovernanceHandlerTests).</summary>
public class PartnerComplianceHandlerTests
{
    private static readonly DateTimeOffset Now = PartnerTestData.DefaultNow;

    private readonly Mock<IPartnerRepository> _repository = new();
    private readonly Mock<IProgramAreaRepository> _programAreas = new();
    private readonly Mock<IRedFlagRepository> _redFlags = new();
    private readonly Mock<ICurrentUserContext> _currentUser = new();

    public PartnerComplianceHandlerTests()
    {
        _programAreas.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _redFlags.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
    }

    // A bare contact repository: GetPrimaryForPartnerAsync returns null by default, which is all these cases need.
    private UpdatePartnerComplianceCommandHandler Handler() =>
        new(_repository.Object, _programAreas.Object, _redFlags.Object, new Mock<IContactRepository>().Object,
            TimeProvider.System, PartnerTestData.NameResolver().Object, new StubAggregateChangeProbe(),
            _currentUser.Object);

    private PartnerAggregate Seeded()
    {
        var partner = PartnerTestData.ValidPartner("Acme", Now);
        _repository.Setup(r => r.GetWithReferencesAsync(partner.Id, It.IsAny<CancellationToken>())).ReturnsAsync(partner);
        _repository.Setup(r => r.UpdateAsync(It.IsAny<PartnerAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        return partner;
    }

    [Fact]
    public async Task DueDiligence_Set_ChangesStatus()
    {
        var partner = Seeded();

        var result = await Handler().Handle(
            new UpdatePartnerComplianceCommand(partner.Id, "Approved"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Approved", result.Value.DueDiligenceStatus.Id);
    }

    [Fact]
    public async Task DueDiligence_Change_RecordsTheActingUser()
    {
        var partner = Seeded();
        var user = Guid.NewGuid();
        _currentUser.Setup(u => u.LocalUserId).Returns(user);

        await Handler().Handle(new UpdatePartnerComplianceCommand(partner.Id, "Approved"), CancellationToken.None);

        Assert.Equal(user, partner.DueDiligenceChangedByUserId);
        Assert.NotNull(partner.DueDiligenceChangedOnUtc);
    }

    [Fact]
    public async Task ComplianceUpdate_LeavesTheDerivedRiskUntouched()
    {
        // Compliance is full-replace over everything it owns — and it no longer owns the risk level. A partner
        // sitting on a score of 2.00 stays High across a compliance save that says nothing about risk.
        var partner = Seeded();
        partner.SetAssessmentScore(2.00m, Now);

        var result = await Handler().Handle(
            new UpdatePartnerComplianceCommand(partner.Id, "InProgress"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("High", result.Value.RiskLevel.Id);
    }

    [Fact]
    public async Task SuppliedAssessment_Replaces()
    {
        var partner = Seeded();
        var health = Guid.NewGuid();
        var redFlag = Guid.NewGuid();

        var result = await Handler().Handle(
            new UpdatePartnerComplianceCommand(
                partner.Id,
                "Approved",
                RecommendationSummary: "Repeated audit findings",
                RedFlagIds: new[] { redFlag },
                ProgramAreaJudgements: new[] { new UpdatePartnerComplianceProgramAreaInput(health, "AvoidFor") }),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        // Untouched by this write: the partner is unrated, so it stays Unassessed however its compliance moves.
        Assert.Equal("Unassessed", result.Value.RiskLevel.Id);
        Assert.Equal("Repeated audit findings", result.Value.RecommendationSummary);
        Assert.Equal([redFlag.ToString()], result.Value.RedFlags.Select(r => r.Id));
        Assert.Single(result.Value.ProgramAreaJudgements, p => p.Id == health.ToString() && p.Role == "AvoidFor");
    }

    [Fact]
    public async Task MissingPartner_ReturnsNotFound()
    {
        _repository.Setup(r => r.GetWithReferencesAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PartnerAggregate?)null);

        var result = await Handler().Handle(
            new UpdatePartnerComplianceCommand(Guid.NewGuid(), "InProgress"), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    // The existence check follows the fields: program areas, then red flags, first failure wins. The profile's
    // catalogues are not this request's concern.

    [Fact]
    public async Task UnknownJudgedProgramArea_ReportsProgramAreaJudgements()
    {
        var partner = Seeded();
        _programAreas.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await Handler().Handle(
            new UpdatePartnerComplianceCommand(
                partner.Id,
                "InProgress",
                ProgramAreaJudgements: new[] { new UpdatePartnerComplianceProgramAreaInput(Guid.NewGuid(), "AvoidFor") }),
            CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Equal("ProgramAreaJudgements", Assert.Single(result.ValidationErrors).Identifier);
    }

    [Fact]
    public async Task UnknownRedFlag_ReportsRedFlagIds()
    {
        var partner = Seeded();
        _redFlags.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await Handler().Handle(
            new UpdatePartnerComplianceCommand(partner.Id, "InProgress", RedFlagIds: new[] { Guid.NewGuid() }),
            CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Equal("RedFlagIds", Assert.Single(result.ValidationErrors).Identifier);
    }

    [Fact]
    public async Task ProgramAreasAreCheckedBeforeRedFlags()
    {
        var partner = Seeded();
        _programAreas.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _redFlags.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await Handler().Handle(
            new UpdatePartnerComplianceCommand(
                partner.Id,
                "InProgress",
                RedFlagIds: new[] { Guid.NewGuid() },
                ProgramAreaJudgements: new[] { new UpdatePartnerComplianceProgramAreaInput(Guid.NewGuid(), "AvoidFor") }),
            CancellationToken.None);

        Assert.Equal("ProgramAreaJudgements", Assert.Single(result.ValidationErrors).Identifier);
    }

    // Validation: the 400s come from the validator, not from the aggregate's guard.

    [Fact]
    public void MissingDueDiligenceStatus_FailsValidation()
    {
        var result = new UpdatePartnerComplianceCommandValidator()
            .Validate(new UpdatePartnerComplianceCommand(Guid.NewGuid(), string.Empty));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void UnknownDueDiligenceStatus_FailsValidation()
    {
        var result = new UpdatePartnerComplianceCommandValidator()
            .Validate(new UpdatePartnerComplianceCommand(Guid.NewGuid(), "Nonsense"));

        Assert.False(result.IsValid);
    }

    /// <summary>A judgement is ours to make; Serves is the partner's own claim. The validator produces the 400 —
    /// the aggregate's guard is only the backstop, and would surface as a 500.</summary>
    [Fact]
    public void ServesAsAJudgement_FailsValidation()
    {
        var result = new UpdatePartnerComplianceCommandValidator()
            .Validate(new UpdatePartnerComplianceCommand(
                Guid.NewGuid(),
                "InProgress",
                ProgramAreaJudgements: new[] { new UpdatePartnerComplianceProgramAreaInput(Guid.NewGuid(), "Serves") }));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void EmptyProgramAreaId_FailsValidation()
    {
        var result = new UpdatePartnerComplianceCommandValidator()
            .Validate(new UpdatePartnerComplianceCommand(
                Guid.NewGuid(),
                "InProgress",
                ProgramAreaJudgements: new[] { new UpdatePartnerComplianceProgramAreaInput(Guid.Empty, "AvoidFor") }));

        Assert.False(result.IsValid);
    }
}
