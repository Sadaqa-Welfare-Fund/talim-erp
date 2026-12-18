using Ardalis.Result;
using Ardalis.Specification;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Catalogues.AssessmentCriteria.Commands.CreateAssessmentCriteria;
using Talim.Erp.Srm.Application.Features.Catalogues.AssessmentCriteria.Commands.UpdateAssessmentCriterion;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Aggregates;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The AssessmentCriterion catalogue's write side. It behaves like the other catalogues' — bulk create is
/// idempotent, update keeps the name unique — with one difference that shows up in every test here: both
/// rules are scoped to the criterion's partner type, so the same name under a different type is not a
/// collision. The parent's existence is a PartnerTypes rule and is asked through that repository, which is
/// why the create handler takes two.
/// </summary>
public class AssessmentCriterionCatalogueHandlerTests
{
    private static readonly Guid NgoTypeId = Guid.NewGuid();

    private readonly Mock<IAssessmentCriterionRepository> _repository = new();
    private readonly Mock<IPartnerTypeRepository> _partnerTypes = new();

    public AssessmentCriterionCatalogueHandlerTests() => SetupPartnerTypeExists(true);

    private void SetupPartnerTypeExists(bool exists) =>
        _partnerTypes
            .Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(exists);

    private CreateAssessmentCriteriaCommandHandler CreateHandler() =>
        new(_repository.Object, _partnerTypes.Object);

    /// <summary>The specification the handler passes already carries the partner-type scope, so what the mock
    /// returns stands for "the criteria of that type whose names are in the payload".</summary>
    private void SetupExisting(params AssessmentCriterion[] existing) =>
        _repository
            .Setup(r => r.ListAsync(It.IsAny<ISpecification<AssessmentCriterion>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing.ToList());

    private List<AssessmentCriterion> CaptureInserted()
    {
        var inserted = new List<AssessmentCriterion>();
        _repository
            .Setup(r => r.AddRangeAsync(It.IsAny<IEnumerable<AssessmentCriterion>>(), It.IsAny<CancellationToken>()))
            .Callback((IEnumerable<AssessmentCriterion> items, CancellationToken _) => inserted.AddRange(items))
            .ReturnsAsync((IEnumerable<AssessmentCriterion> items, CancellationToken _) => items);
        return inserted;
    }

    [Fact]
    public async Task Create_PersistsNewNames_UnderTheRoutePartnerType()
    {
        SetupExisting();
        var inserted = CaptureInserted();

        var result = await CreateHandler().Handle(
            new CreateAssessmentCriteriaCommand(NgoTypeId, ["Communication", "Distribution"]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(["Communication", "Distribution"], inserted.Select(c => c.Name));
        Assert.All(inserted, c => Assert.Equal(NgoTypeId, c.PartnerTypeId));
        Assert.All(inserted, c => Assert.True(c.IsActive));
    }

    [Fact]
    public async Task Create_UnknownPartnerType_ReturnsInvalid()
    {
        SetupPartnerTypeExists(false);
        var inserted = CaptureInserted();

        var result = await CreateHandler().Handle(
            new CreateAssessmentCriteriaCommand(Guid.NewGuid(), ["Communication"]), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "PartnerTypeId");
        Assert.Empty(inserted);
    }

    [Fact]
    public async Task Create_SkipsExistingNames_CaseInsensitively()
    {
        SetupExisting(AssessmentCriterion.Create(NgoTypeId, "Communication"));
        var inserted = CaptureInserted();

        var result = await CreateHandler().Handle(
            new CreateAssessmentCriteriaCommand(NgoTypeId, ["COMMUNICATION", "Distribution"]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(["Distribution"], inserted.Select(c => c.Name));
    }

    [Fact]
    public async Task Create_CollapsesDuplicatesWithinTheRequest()
    {
        SetupExisting();
        var inserted = CaptureInserted();

        await CreateHandler().Handle(
            new CreateAssessmentCriteriaCommand(NgoTypeId, ["Communication", "communication", " COMMUNICATION "]),
            CancellationToken.None);

        Assert.Single(inserted);
    }

    /// <summary>The deviation from the other catalogues, at the handler level: the existing-name lookup is
    /// scoped to the partner type, so a name another type already uses does not suppress the insert.</summary>
    [Fact]
    public async Task Create_NameTakenUnderAnotherPartnerType_StillInserts()
    {
        // The scoped specification finds nothing for this partner type even though another type has the name.
        SetupExisting();
        var inserted = CaptureInserted();

        var result = await CreateHandler().Handle(
            new CreateAssessmentCriteriaCommand(NgoTypeId, ["Communication"]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(["Communication"], inserted.Select(c => c.Name));
        Assert.Equal(NgoTypeId, Assert.Single(inserted).PartnerTypeId);
    }

    [Fact]
    public async Task Create_AllNamesKnown_InsertsNothing()
    {
        SetupExisting(AssessmentCriterion.Create(NgoTypeId, "Communication"));
        var inserted = CaptureInserted();

        var result = await CreateHandler().Handle(
            new CreateAssessmentCriteriaCommand(NgoTypeId, ["Communication"]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(inserted);
        _repository.Verify(
            r => r.AddRangeAsync(It.IsAny<IEnumerable<AssessmentCriterion>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Update_UnknownId_ReturnsNotFound()
    {
        _repository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AssessmentCriterion?)null);

        var result = await new UpdateAssessmentCriterionCommandHandler(_repository.Object).Handle(
            new UpdateAssessmentCriterionCommand(Guid.NewGuid(), "Communication", true), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task Update_NameTakenWithinTheSamePartnerType_ReturnsInvalid()
    {
        var target = AssessmentCriterion.Create(NgoTypeId, "Communication");
        var other = AssessmentCriterion.Create(NgoTypeId, "Distribution");
        _repository.Setup(r => r.GetByIdAsync(target.Id, It.IsAny<CancellationToken>())).ReturnsAsync(target);
        _repository.Setup(r => r.FirstOrDefaultAsync(
                It.IsAny<ISpecification<AssessmentCriterion>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(other);

        var result = await new UpdateAssessmentCriterionCommandHandler(_repository.Object).Handle(
            new UpdateAssessmentCriterionCommand(target.Id, "Distribution", true), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "Name");
    }

    /// <summary>The by-name lookup is scoped to the loaded criterion's own partner type, so another type's
    /// criterion of the same name is never returned and the rename goes through.</summary>
    [Fact]
    public async Task Update_NameTakenUnderAnotherPartnerType_Succeeds()
    {
        var target = AssessmentCriterion.Create(NgoTypeId, "Communication");
        _repository.Setup(r => r.GetByIdAsync(target.Id, It.IsAny<CancellationToken>())).ReturnsAsync(target);
        _repository.Setup(r => r.FirstOrDefaultAsync(
                It.IsAny<ISpecification<AssessmentCriterion>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AssessmentCriterion?)null);

        var result = await new UpdateAssessmentCriterionCommandHandler(_repository.Object).Handle(
            new UpdateAssessmentCriterionCommand(target.Id, "Distribution", true), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Distribution", result.Value.Name);
    }

    [Fact]
    public async Task Update_SameCriterionKeepingItsOwnName_RetiresIt()
    {
        var target = AssessmentCriterion.Create(NgoTypeId, "Communication");
        _repository.Setup(r => r.GetByIdAsync(target.Id, It.IsAny<CancellationToken>())).ReturnsAsync(target);
        // The name lookup finds the very criterion being updated — not a collision.
        _repository.Setup(r => r.FirstOrDefaultAsync(
                It.IsAny<ISpecification<AssessmentCriterion>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(target);

        var result = await new UpdateAssessmentCriterionCommandHandler(_repository.Object).Handle(
            new UpdateAssessmentCriterionCommand(target.Id, "Communication", false), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.IsActive);
        Assert.Equal(NgoTypeId, result.Value.PartnerTypeId);
    }
}
