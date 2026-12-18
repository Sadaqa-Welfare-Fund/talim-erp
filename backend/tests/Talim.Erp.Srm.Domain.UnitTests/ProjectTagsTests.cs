using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Projects.ValueObjects;
using ProjectAggregate = Talim.Erp.Srm.Domain.Projects.Aggregates.Project;

namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>
/// Project carries tags through the shared tag core, like Campaign, Contact and Partner: full replace, normalized,
/// diffed. These pin the wiring — the rules themselves are <c>TagLinksTests</c>'.
/// </summary>
public class ProjectTagsTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static ProjectAggregate NewProject() => ProjectAggregate.Create(
        "Wells", "2026-RAM-YEM-01", 2026, 1, Now, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        ProjectPeriod.Create(new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero)),
        ProjectPriority.Low, Guid.NewGuid(), 1.5m);

    [Fact]
    public void NewProject_HasNoTags()
    {
        var project = NewProject();

        Assert.Empty(project.Tags);
        Assert.Empty(project.TagIds);
    }

    [Fact]
    public void SetTags_ReplacesTheWholeSet()
    {
        var project = NewProject();
        var second = Guid.NewGuid();

        project.SetTags([Guid.NewGuid()]);
        project.SetTags([second]);

        Assert.Equal([second], project.TagIds);
    }

    [Fact]
    public void SetTags_DeDuplicatesAndDropsEmptyIds()
    {
        var project = NewProject();
        var tagId = Guid.NewGuid();

        project.SetTags([tagId, tagId, Guid.Empty]);

        Assert.Equal([tagId], project.TagIds);
    }

    [Fact]
    public void SetTags_LeavesHeldLinksUntouched()
    {
        var project = NewProject();
        var kept = Guid.NewGuid();
        project.SetTags([kept]);
        var held = project.Tags.Single();

        project.SetTags([kept, Guid.NewGuid()]);

        Assert.Same(held, project.Tags.Single(t => t.TagId == kept));
    }

    [Fact]
    public void SetTags_WithNothing_ClearsThem()
    {
        var project = NewProject();
        project.SetTags([Guid.NewGuid()]);

        project.SetTags(null);

        Assert.Empty(project.Tags);
    }
}
