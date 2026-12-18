using Ardalis.Result;
using Ardalis.Specification;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Catalogues.TaskTypes.Commands.CreateTaskTypes;
using Talim.Erp.Srm.Application.Features.Catalogues.TaskTypes.Commands.UpdateTaskType;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Specifications;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The TaskType catalogue's write side: bulk create is idempotent (existing names and in-payload duplicates are
/// skipped, case-insensitively) and update keeps the name unique against the other rows.
/// </summary>
public class TaskTypeCatalogueHandlerTests
{
    private readonly Mock<ITaskTypeRepository> _repository = new();

    public TaskTypeCatalogueHandlerTests() => SetupByNames();

    private CreateTaskTypesCommandHandler CreateHandler() => new(_repository.Object);

    private void SetupByNames(params TaskType[] existing) =>
        _repository
            .Setup(r => r.ListAsync(It.IsAny<TaskTypesByNamesSpecification>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing.ToList());

    private List<TaskType> CaptureInserted()
    {
        var inserted = new List<TaskType>();
        _repository
            .Setup(r => r.AddRangeAsync(It.IsAny<IEnumerable<TaskType>>(), It.IsAny<CancellationToken>()))
            .Callback((IEnumerable<TaskType> types, CancellationToken _) => inserted.AddRange(types))
            .ReturnsAsync((IEnumerable<TaskType> types, CancellationToken _) => types);
        return inserted;
    }

    [Fact]
    public async Task Create_PersistsNewTypesAsActive()
    {
        var inserted = CaptureInserted();

        var result = await CreateHandler().Handle(
            new CreateTaskTypesCommand(["To-do", "Call", "Meeting"]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(["To-do", "Call", "Meeting"], inserted.Select(t => t.Name));
        Assert.All(inserted, t => Assert.True(t.IsActive));
    }

    [Fact]
    public async Task Create_SkipsExistingNames_CaseInsensitively()
    {
        SetupByNames(TaskType.Create("Call"));
        var inserted = CaptureInserted();

        var result = await CreateHandler().Handle(
            new CreateTaskTypesCommand(["CALL", "Meeting"]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(["Meeting"], inserted.Select(t => t.Name));
    }

    [Fact]
    public async Task Create_CollapsesDuplicateNamesWithinTheRequest()
    {
        var inserted = CaptureInserted();

        await CreateHandler().Handle(
            new CreateTaskTypesCommand(["Meeting", "meeting"]), CancellationToken.None);

        Assert.Single(inserted);
    }

    /// <summary>Every name already present means nothing to write — the operation still succeeds, so a replayed
    /// request is a no-op rather than an error.</summary>
    [Fact]
    public async Task Create_AllNamesExisting_InsertsNothingAndSucceeds()
    {
        SetupByNames(TaskType.Create("Call"));

        var result = await CreateHandler().Handle(new CreateTaskTypesCommand(["Call"]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        _repository.Verify(
            r => r.AddRangeAsync(It.IsAny<IEnumerable<TaskType>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_UnknownId_ReturnsNotFound()
    {
        _repository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((TaskType?)null);

        var result = await new UpdateTaskTypeCommandHandler(_repository.Object).Handle(
            new UpdateTaskTypeCommand(Guid.NewGuid(), "Call", true), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task Update_NameTakenByAnotherType_ReturnsInvalid()
    {
        var target = TaskType.Create("Call");
        var other = TaskType.Create("Meeting");
        _repository.Setup(r => r.GetByIdAsync(target.Id, It.IsAny<CancellationToken>())).ReturnsAsync(target);
        _repository.Setup(r => r.FirstOrDefaultAsync(It.IsAny<ISpecification<TaskType>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(other);

        var result = await new UpdateTaskTypeCommandHandler(_repository.Object).Handle(
            new UpdateTaskTypeCommand(target.Id, "Meeting", true), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "Name");
    }

    /// <summary>The name lookup finding the very row being updated is not a collision — otherwise flipping only
    /// <c>IsActive</c> would be impossible.</summary>
    [Fact]
    public async Task Update_SameTypeKeepingItsOwnName_Succeeds()
    {
        var target = TaskType.Create("Call");
        _repository.Setup(r => r.GetByIdAsync(target.Id, It.IsAny<CancellationToken>())).ReturnsAsync(target);
        _repository.Setup(r => r.FirstOrDefaultAsync(It.IsAny<ISpecification<TaskType>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(target);

        var result = await new UpdateTaskTypeCommandHandler(_repository.Object).Handle(
            new UpdateTaskTypeCommand(target.Id, "Call", false), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.IsActive);
    }
}
