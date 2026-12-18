using Ardalis.Result;
using Ardalis.Specification;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Catalogues.Tags.Commands.CreateTags;
using Talim.Erp.Srm.Application.Features.Catalogues.Tags.Commands.UpdateTag;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Specifications;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The Tag catalogue's write side: bulk create is idempotent (existing names and in-payload duplicates are
/// skipped, case-insensitively) and update keeps the name unique against the other rows.
/// </summary>
public class TagCatalogueHandlerTests
{
    private readonly Mock<ITagRepository> _repository = new();

    public TagCatalogueHandlerTests() => SetupByNames();

    private CreateTagsCommandHandler CreateHandler() => new(_repository.Object);

    private void SetupByNames(params Tag[] existing) =>
        _repository
            .Setup(r => r.ListAsync(It.IsAny<TagsByNamesSpecification>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing.ToList());

    private List<Tag> CaptureInserted()
    {
        var inserted = new List<Tag>();
        _repository
            .Setup(r => r.AddRangeAsync(It.IsAny<IEnumerable<Tag>>(), It.IsAny<CancellationToken>()))
            .Callback((IEnumerable<Tag> tags, CancellationToken _) => inserted.AddRange(tags))
            .ReturnsAsync((IEnumerable<Tag> tags, CancellationToken _) => tags);
        return inserted;
    }

    [Fact]
    public async Task Create_PersistsNewTagsAsActive()
    {
        var inserted = CaptureInserted();

        var result = await CreateHandler().Handle(
            new CreateTagsCommand(["Follow-up", "Urgent review"]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(["Follow-up", "Urgent review"], inserted.Select(t => t.Name));
        Assert.All(inserted, t => Assert.True(t.IsActive));
    }

    [Fact]
    public async Task Create_SkipsExistingNames_CaseInsensitively()
    {
        SetupByNames(Tag.Create("Follow-up"));
        var inserted = CaptureInserted();

        var result = await CreateHandler().Handle(
            new CreateTagsCommand(["FOLLOW-UP", "Urgent review"]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(["Urgent review"], inserted.Select(t => t.Name));
    }

    [Fact]
    public async Task Create_CollapsesDuplicateNamesWithinTheRequest()
    {
        var inserted = CaptureInserted();

        await CreateHandler().Handle(new CreateTagsCommand(["Follow-up", "follow-up"]), CancellationToken.None);

        Assert.Single(inserted);
    }

    /// <summary>Every name already present means nothing to write — the operation still succeeds, so a replayed
    /// request is a no-op rather than an error.</summary>
    [Fact]
    public async Task Create_AllNamesExisting_InsertsNothingAndSucceeds()
    {
        SetupByNames(Tag.Create("Follow-up"));

        var result = await CreateHandler().Handle(new CreateTagsCommand(["Follow-up"]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _repository.Verify(
            r => r.AddRangeAsync(It.IsAny<IEnumerable<Tag>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_UnknownId_ReturnsNotFound()
    {
        _repository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Tag?)null);

        var result = await new UpdateTagCommandHandler(_repository.Object).Handle(
            new UpdateTagCommand(Guid.NewGuid(), "Follow-up", true), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task Update_NameTakenByAnotherTag_ReturnsInvalid()
    {
        var target = Tag.Create("Follow-up");
        var other = Tag.Create("Urgent review");
        _repository.Setup(r => r.GetByIdAsync(target.Id, It.IsAny<CancellationToken>())).ReturnsAsync(target);
        _repository.Setup(r => r.FirstOrDefaultAsync(It.IsAny<ISpecification<Tag>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(other);

        var result = await new UpdateTagCommandHandler(_repository.Object).Handle(
            new UpdateTagCommand(target.Id, "Urgent review", true), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "Name");
    }

    /// <summary>The name lookup finding the very row being updated is not a collision — otherwise flipping only
    /// <c>IsActive</c> would be impossible.</summary>
    [Fact]
    public async Task Update_SameTagKeepingItsOwnName_Succeeds()
    {
        var target = Tag.Create("Follow-up");
        _repository.Setup(r => r.GetByIdAsync(target.Id, It.IsAny<CancellationToken>())).ReturnsAsync(target);
        _repository.Setup(r => r.FirstOrDefaultAsync(It.IsAny<ISpecification<Tag>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(target);

        var result = await new UpdateTagCommandHandler(_repository.Object).Handle(
            new UpdateTagCommand(target.Id, "Follow-up", false), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.IsActive);
    }
}
