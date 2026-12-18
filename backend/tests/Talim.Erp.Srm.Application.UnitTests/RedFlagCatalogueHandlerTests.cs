using Ardalis.Result;
using Ardalis.Specification;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Catalogues.RedFlags.Commands.CreateRedFlags;
using Talim.Erp.Srm.Application.Features.Catalogues.RedFlags.Commands.UpdateRedFlag;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags.Aggregates;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The RedFlag catalogue's write side: bulk create is idempotent (existing names and in-payload duplicates
/// are skipped, so re-running a seed is safe) and update keeps the name unique.
/// </summary>
public class RedFlagCatalogueHandlerTests
{
    private readonly Mock<IRedFlagRepository> _repository = new();

    private CreateRedFlagsCommandHandler CreateHandler() => new(_repository.Object);

    private void SetupExisting(params RedFlag[] existing) =>
        _repository
            .Setup(r => r.ListAsync(It.IsAny<ISpecification<RedFlag>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing.ToList());

    private List<RedFlag> CaptureInserted()
    {
        var inserted = new List<RedFlag>();
        _repository
            .Setup(r => r.AddRangeAsync(It.IsAny<IEnumerable<RedFlag>>(), It.IsAny<CancellationToken>()))
            .Callback((IEnumerable<RedFlag> flags, CancellationToken _) => inserted.AddRange(flags))
            .ReturnsAsync((IEnumerable<RedFlag> flags, CancellationToken _) => flags);
        return inserted;
    }

    [Fact]
    public async Task Create_PersistsNewNames()
    {
        SetupExisting();
        var inserted = CaptureInserted();

        var result = await CreateHandler().Handle(
            new CreateRedFlagsCommand(["Financial Irregularity", "Compliance Issue"]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(["Financial Irregularity", "Compliance Issue"], inserted.Select(f => f.Name));
        Assert.All(inserted, f => Assert.True(f.IsActive));
    }

    [Fact]
    public async Task Create_SkipsExistingNames_CaseInsensitively()
    {
        SetupExisting(RedFlag.Create("Compliance Issue"));
        var inserted = CaptureInserted();

        var result = await CreateHandler().Handle(
            new CreateRedFlagsCommand(["COMPLIANCE ISSUE", "Reputational Concern"]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(["Reputational Concern"], inserted.Select(f => f.Name));
    }

    [Fact]
    public async Task Create_CollapsesDuplicatesWithinTheRequest()
    {
        SetupExisting();
        var inserted = CaptureInserted();

        await CreateHandler().Handle(
            new CreateRedFlagsCommand(["Other", "other", " OTHER "]), CancellationToken.None);

        Assert.Single(inserted);
    }

    [Fact]
    public async Task Create_AllNamesKnown_InsertsNothing()
    {
        SetupExisting(RedFlag.Create("Other"));
        var inserted = CaptureInserted();

        var result = await CreateHandler().Handle(new CreateRedFlagsCommand(["Other"]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(inserted);
        _repository.Verify(
            r => r.AddRangeAsync(It.IsAny<IEnumerable<RedFlag>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_UnknownId_ReturnsNotFound()
    {
        _repository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((RedFlag?)null);

        var result = await new UpdateRedFlagCommandHandler(_repository.Object).Handle(
            new UpdateRedFlagCommand(Guid.NewGuid(), "Other", true), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task Update_NameTakenByAnotherFlag_ReturnsInvalid()
    {
        var target = RedFlag.Create("Compliance Issue");
        var other = RedFlag.Create("Other");
        _repository.Setup(r => r.GetByIdAsync(target.Id, It.IsAny<CancellationToken>())).ReturnsAsync(target);
        _repository.Setup(r => r.FirstOrDefaultAsync(It.IsAny<ISpecification<RedFlag>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(other);

        var result = await new UpdateRedFlagCommandHandler(_repository.Object).Handle(
            new UpdateRedFlagCommand(target.Id, "Other", true), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "Name");
    }

    [Fact]
    public async Task Update_SameFlagKeepingItsOwnName_Succeeds()
    {
        var target = RedFlag.Create("Compliance Issue");
        _repository.Setup(r => r.GetByIdAsync(target.Id, It.IsAny<CancellationToken>())).ReturnsAsync(target);
        // The name lookup finds the very flag being updated — not a collision.
        _repository.Setup(r => r.FirstOrDefaultAsync(It.IsAny<ISpecification<RedFlag>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(target);

        var result = await new UpdateRedFlagCommandHandler(_repository.Object).Handle(
            new UpdateRedFlagCommand(target.Id, "Compliance Issue", false), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.IsActive);
    }
}
