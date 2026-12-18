using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Features.Tasks.Commands.CreateTask;
using Talim.Erp.Srm.Application.Features.Tasks.Commands.UpdateTask;
using Talim.Erp.Srm.Application.Features.Tasks.Queries.ListTasks;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>The tag cap, on every task request that names tags: a write may not attach more than
/// <see cref="TagAssignment.MaxTagsPerRecord"/>, and the list filter may not AND more than that. Counted over the
/// normalized set, so duplicates never push a request over.</summary>
public class TaskTagCapValidatorTests
{
    private static List<Guid> Tags(int count) => Enumerable.Range(0, count).Select(_ => Guid.NewGuid()).ToList();

    private static readonly List<Guid> AtCap = Tags(TagAssignment.MaxTagsPerRecord);
    private static readonly List<Guid> OverCap = Tags(TagAssignment.MaxTagsPerRecord + 1);

    private static CreateTaskCommand Create(IReadOnlyList<Guid> tagIds) =>
        new("Call", DateTimeOffset.UtcNow.AddDays(1), Guid.NewGuid(), Guid.NewGuid(), null, null,
            Guid.NewGuid(), null, null, null, tagIds);

    private static UpdateTaskCommand Update(IReadOnlyList<Guid> tagIds) =>
        new(Guid.NewGuid(), "Call", DateTimeOffset.UtcNow.AddDays(1), Guid.NewGuid(), Guid.NewGuid(), null,
            PartnerId: Guid.NewGuid(), TagIds: tagIds);

    [Fact]
    public void Create_OverTheCap_IsRejectedOnTagIds()
    {
        var result = new CreateTaskCommandValidator().Validate(Create(OverCap));

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateTaskCommand.TagIds));
    }

    [Fact]
    public void Create_AtTheCapWithDuplicates_IsValid()
    {
        Assert.True(new CreateTaskCommandValidator().Validate(Create([.. AtCap, AtCap[0]])).IsValid);
    }

    [Fact]
    public void Update_OverTheCap_IsRejectedOnTagIds()
    {
        var result = new UpdateTaskCommandValidator().Validate(Update(OverCap));

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateTaskCommand.TagIds));
    }

    [Fact]
    public void Update_AtTheCap_IsValid()
    {
        Assert.True(new UpdateTaskCommandValidator().Validate(Update(AtCap)).IsValid);
    }

    [Fact]
    public void List_OverTheCap_IsRejectedOnTagIds()
    {
        var result = new ListTasksQueryValidator().Validate(new ListTasksQuery(TagIds: OverCap));

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(ListTasksQuery.TagIds));
    }

    [Fact]
    public void List_AtTheCap_IsValid()
    {
        Assert.True(new ListTasksQueryValidator().Validate(new ListTasksQuery(TagIds: AtCap)).IsValid);
    }
}
