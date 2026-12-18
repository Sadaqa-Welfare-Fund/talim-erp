using Ardalis.Result;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Projects.Commands.SetProjectTags;
using Talim.Erp.Srm.Application.Features.Projects.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Projects.Events;
using Talim.Erp.Srm.Domain.Projects.ValueObjects;
using ProjectAggregate = Talim.Erp.Srm.Domain.Projects.Aggregates.Project;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>The tags-only write behind the project details card: replaces the tag set and nothing else, under the
/// same rule A and cap as the full update.</summary>
public class SetProjectTagsTests
{
    private static readonly DateTimeOffset Start = new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset End = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly Mock<IProjectRepository> _repository = new();
    private readonly Mock<IProjectCatalogueNameResolver> _names = new();
    private readonly Mock<ITagRepository> _tags = new();

    public SetProjectTagsTests()
    {
        _names.Setup(n => n.ResolveAsync(It.IsAny<ProjectAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ProjectCatalogueNames.Empty);
        _repository.Setup(r => r.UpdateAsync(It.IsAny<ProjectAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
    }

    private void KnownTags(params Tag[] known) =>
        _tags.Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IEnumerable<Guid> ids, CancellationToken _) =>
                known.Where(t => ids.Contains(t.Id)).ToList());

    private SetProjectTagsCommandHandler Handler(params string[] modified) =>
        new(_repository.Object, _names.Object, _tags.Object, TimeProvider.System, new StubAggregateChangeProbe(modified));

    private ProjectAggregate Seeded(params Guid[] tagIds)
    {
        var project = ProjectAggregate.Create(
            "Wells", "2026-RAM-YEM-01", 2026, 1, Start, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            ProjectPeriod.Create(Start, End), ProjectPriority.Low, Guid.NewGuid(), 1.5m);
        project.SetTags(tagIds);
        project.ClearDomainEvents();
        _repository.Setup(r => r.GetWithTagsAsync(project.Id, It.IsAny<CancellationToken>())).ReturnsAsync(project);
        return project;
    }

    [Fact]
    public async Task Replaces_the_tag_set_and_persists()
    {
        var held = Tag.Create("Donor");
        var added = Tag.Create("Media");
        KnownTags(held, added);
        var record = Seeded(held.Id);

        var result = await Handler().Handle(new SetProjectTagsCommand(record.Id, [held.Id, added.Id]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(new[] { held.Id, added.Id }.Order(), record.TagIds.Order());
        _repository.Verify(r => r.UpdateAsync(record, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Leaves_every_other_field_untouched()
    {
        KnownTags();
        var record = Seeded();
        var before = (record.Title, record.Description, record.PartnerId, record.Priority);

        var result = await Handler().Handle(new SetProjectTagsCommand(record.Id, []), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(before, (record.Title, record.Description, record.PartnerId, record.Priority));
    }

    [Fact]
    public async Task An_empty_list_clears_the_tags()
    {
        var record = Seeded(Guid.NewGuid());

        var result = await Handler().Handle(new SetProjectTagsCommand(record.Id, []), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(record.TagIds);
    }

    [Fact]
    public async Task Unknown_record_is_not_found()
    {
        var result = await Handler().Handle(new SetProjectTagsCommand(Guid.NewGuid(), []), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task Keeping_a_held_retired_tag_succeeds()
    {
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(retired);
        var record = Seeded(retired.Id);

        var result = await Handler().Handle(new SetProjectTagsCommand(record.Id, [retired.Id]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal([retired.Id], record.TagIds);
    }

    [Fact]
    public async Task Adding_a_retired_tag_is_invalid_and_writes_nothing()
    {
        var held = Tag.Create("Donor");
        var retired = Tag.Create("Legacy", isActive: false);
        KnownTags(held, retired);
        var record = Seeded(held.Id);

        var result = await Handler().Handle(new SetProjectTagsCommand(record.Id, [held.Id, retired.Id]), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "TagIds"
            && e.ErrorMessage == TagAssignment.RetiredTagsMessage);
        Assert.Equal([held.Id], record.TagIds);
        _repository.Verify(r => r.UpdateAsync(It.IsAny<ProjectAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task An_unknown_tag_is_invalid()
    {
        KnownTags();
        var record = Seeded();

        var result = await Handler().Handle(new SetProjectTagsCommand(record.Id, [Guid.NewGuid()]), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "TagIds"
            && e.ErrorMessage == TagAssignment.UnknownTagsMessage);
    }

    [Fact]
    public async Task A_change_is_recorded_in_the_activity_log()
    {
        var tag = Tag.Create("Donor");
        KnownTags(tag);
        var record = Seeded();

        await Handler("Tags").Handle(new SetProjectTagsCommand(record.Id, [tag.Id]), CancellationToken.None);

        var updated = Assert.Single(record.DomainEvents.OfType<ProjectUpdatedDomainEvent>());
        Assert.Equal(["Tags"], updated.ChangedFields);
    }

    // ── Validator ────────────────────────────────────────────────────────────

    [Fact]
    public void Validator_rejects_an_empty_id()
    {
        var errors = new SetProjectTagsCommandValidator().Validate(new SetProjectTagsCommand(Guid.Empty, [])).Errors;

        Assert.Contains(errors, e => e.PropertyName == "Id");
    }

    [Fact]
    public void Validator_rejects_more_than_the_cap()
    {
        var over = Enumerable.Range(0, TagAssignment.MaxTagsPerRecord + 1).Select(_ => Guid.NewGuid()).ToList();

        var errors = new SetProjectTagsCommandValidator().Validate(new SetProjectTagsCommand(Guid.NewGuid(), over)).Errors;

        Assert.Contains(errors, e => e.PropertyName == "TagIds" && e.ErrorMessage == TagAssignment.TooManyTagsMessage);
    }

    [Fact]
    public void Validator_accepts_the_cap()
    {
        var at = Enumerable.Range(0, TagAssignment.MaxTagsPerRecord).Select(_ => Guid.NewGuid()).ToList();

        Assert.Empty(new SetProjectTagsCommandValidator().Validate(new SetProjectTagsCommand(Guid.NewGuid(), at)).Errors);
    }
}
