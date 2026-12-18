using Ardalis.Result;
using Ardalis.Specification;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Application.Features.Partners.Commands.UpdatePartner;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Domain.Partners.Events;
using Talim.Erp.Srm.Domain.Partners.ValueObjects;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Application.UnitTests;

// The handler assumes a validated command (see UpdatePartnerCommandValidatorTests) and only loads,
// resolves + applies the profile, and persists. These tests cover the not-found path and the happy path.
public class UpdatePartnerCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly Mock<IPartnerRepository> _repository = new();
    private readonly Mock<ICountryRepository> _countries = new();
    private readonly Mock<ICityRepository> _cities = new();
    private readonly Mock<ILanguageRepository> _languages = new();
    private readonly Mock<IProgramAreaRepository> _programAreas = new();
    private readonly Mock<IPartnerTypeRepository> _partnerTypes = new();

    public UpdatePartnerCommandHandlerTests()
    {
        // The address country id and partner type id reference catalogues; make the existence checks pass.
        // No red-flag repository: red flags are assessment and are not this endpoint's concern.
        _countries.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _cities.Setup(r => r.ExistsInCountryAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _languages.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _programAreas.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _partnerTypes.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
    }

    // A bare contact repository: GetPrimaryForPartnerAsync returns null by default, which is all these cases
    // need — none sets a primary contact, and none asserts one.
    private UpdatePartnerCommandHandler CreateHandler(params string[] detectedFields) =>
        new(_repository.Object, _countries.Object, _cities.Object, _programAreas.Object, _partnerTypes.Object,
            new Mock<IContactRepository>().Object, PartnerTestData.NameResolver().Object,
            new StubAggregateChangeProbe(detectedFields), TimeProvider.System,
            new Mock<ITagRepository>().Object);

    private PartnerAggregate SeededPartner()
    {
        var partner = PartnerTestData.ValidPartner("Old Name", Now);
        _repository.Setup(r => r.GetWithReferencesAsync(partner.Id, It.IsAny<CancellationToken>())).ReturnsAsync(partner);
        _repository.Setup(r => r.UpdateAsync(It.IsAny<PartnerAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        return partner;
    }

    [Fact]
    public async Task Handle_RenamingToAnotherPartnersName_ReturnsInvalidOnTheName()
    {
        var partner = SeededPartner();
        _repository
            .Setup(r => r.FirstOrDefaultAsync(It.IsAny<ISpecification<PartnerAggregate>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PartnerTestData.ValidPartner("Taken Name"));

        var result = await CreateHandler().Handle(
            PartnerTestData.ValidUpdateCommand(partner.Id, "Taken Name"), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == nameof(UpdatePartnerCommand.Name));
        _repository.Verify(r => r.UpdateAsync(It.IsAny<PartnerAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_KeepingItsOwnName_Succeeds()
    {
        // The lookup finds the partner being edited, which is what happens on every save that does not rename it.
        // Without the self-exclusion this is a false duplicate and the partner becomes unsaveable.
        var partner = SeededPartner();
        _repository
            .Setup(r => r.FirstOrDefaultAsync(It.IsAny<ISpecification<PartnerAggregate>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(partner);

        var result = await CreateHandler().Handle(
            PartnerTestData.ValidUpdateCommand(partner.Id, "Old Name"), CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Handle_ClearingPhoneAndAddress_Succeeds()
    {
        var partner = SeededPartner();

        var result = await CreateHandler().Handle(
            PartnerTestData.ValidUpdateCommand(partner.Id) with
            {
                Phone = null,
                AddressLine1 = null,
                AddressLine2 = null,
                AddressCityId = null,
                AddressState = null,
                AddressPostalCode = null,
                AddressCountryId = null,
            },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Null(partner.Phone);
        Assert.Null(partner.Address);
    }

    [Fact]
    public async Task Handle_MissingPartner_ReturnsNotFound()
    {
        _repository.Setup(r => r.GetWithReferencesAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PartnerAggregate?)null);

        var result = await CreateHandler().Handle(
            new UpdatePartnerCommand(Guid.NewGuid(), "Acme"), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
        _repository.Verify(r => r.UpdateAsync(It.IsAny<PartnerAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ExistingPartner_AppliesProfileAndPersists()
    {
        var partner = SeededPartner();

        var result = await CreateHandler().Handle(
            PartnerTestData.ValidUpdateCommand(partner.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("New Name", result.Value.Name);
        Assert.Equal(PartnerTestData.DefaultPartnerTypeId.ToString(), result.Value.PartnerType.Id);
        Assert.Equal("ops@acme.org", result.Value.Email);
        _repository.Verify(r => r.UpdateAsync(partner, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_ExistingPartner_KeepsStatusUnchanged()
    {
        var partner = SeededPartner();
        partner.Activate(Now);

        var result = await CreateHandler().Handle(
            PartnerTestData.ValidUpdateCommand(partner.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Active", result.Value.Status.Id);
    }

    /// <summary>The point of the split: the profile endpoint carries no assessment field, so a full-replace
    /// profile update cannot clear one — not even by omission, which is how it clears its own.</summary>
    [Fact]
    public async Task Handle_ExistingPartner_LeavesTheAssessmentStanding()
    {
        var partner = SeededPartner();
        var health = Guid.NewGuid();
        var redFlag = Guid.NewGuid();
        partner.SetAssessmentScore(1.00m, Now);
        partner.SetAssessment("Repeated audit findings", new[] { redFlag });
        partner.SetProgramAreaJudgements(new[] { ProgramAreaAssignment.Create(health, ProgramAreaRole.AvoidFor) });
        partner.SetDueDiligenceStatus(DueDiligenceStatus.Approved, Now, null);

        var result = await CreateHandler().Handle(
            PartnerTestData.ValidUpdateCommand(partner.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Critical", result.Value.RiskLevel.Id);
        Assert.Equal("Repeated audit findings", result.Value.RecommendationSummary);
        Assert.Equal([redFlag.ToString()], result.Value.RedFlags.Select(r => r.Id));
        Assert.Single(result.Value.ProgramAreaJudgements, p => p.Id == health.ToString() && p.Role == "AvoidFor");
        Assert.Equal("Approved", result.Value.DueDiligenceStatus.Id);
    }

    /// <summary>
    /// The wiring, asserted rather than assumed: what the probe reports has to reach the aggregate, or the
    /// trail records every edit as undetected and nobody notices — the row still appears, just emptier.
    /// </summary>
    [Fact]
    public async Task Handle_RecordsTheEdit_NamingWhatTheProbeReported()
    {
        var partner = SeededPartner();

        await CreateHandler("Name", "Website").Handle(
            PartnerTestData.ValidUpdateCommand(partner.Id), CancellationToken.None);

        var recorded = Assert.Single(partner.DomainEvents.OfType<PartnerProfileUpdatedDomainEvent>());
        Assert.Equal(["Name", "Website"], recorded.ChangedFields);
    }

    /// <summary>An edit detection could not see is still an edit. The row exists; it just names nothing.</summary>
    [Fact]
    public async Task Handle_ProbeReportedNothing_StillRecordsTheEdit()
    {
        var partner = SeededPartner();

        await CreateHandler().Handle(
            PartnerTestData.ValidUpdateCommand(partner.Id), CancellationToken.None);

        Assert.Empty(Assert.Single(partner.DomainEvents.OfType<PartnerProfileUpdatedDomainEvent>()).ChangedFields);
    }
}
