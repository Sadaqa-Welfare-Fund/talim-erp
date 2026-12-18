using Ardalis.Result;
using FluentValidation;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Projects.Queries.ListProjectActivity;
using Talim.Erp.Srm.Application.Features.Projects.Queries.ListProjects;

namespace Talim.Erp.Srm.Application.UnitTests;

// The conformance test in Architecture.Tests proves each validator rejects the right values. This proves the
// rejection actually reaches the caller: ValidationBehavior is the component that decides, and it fails open —
// with no validators registered it forwards the request untouched, which is how five paged queries shipped
// unguarded. These exercise the behavior itself, for one list read and one activity read.
public class PagedQueryPipelineTests
{
    private static ValidationBehavior<TRequest, Result<PaginationResult<TItem>>> Behavior<TRequest, TItem>(
        IValidator<TRequest> validator)
        where TRequest : class, Mediator.IMessage =>
        new([validator]);

    private static ValueTask<Result<PaginationResult<TItem>>> Reached<TRequest, TItem>(
        TRequest _, CancellationToken __) =>
        ValueTask.FromResult(Result<PaginationResult<TItem>>.Success(
            new PaginationResult<TItem>([], TotalCount: 0, PageNumber: 1, PageSize: 20)));

    [Fact]
    public async Task ListProjects_OutOfBoundsPageSize_IsRejectedByThePipeline()
    {
        var behavior = Behavior<ListProjectsQuery, ProjectListItemDto>(new ListProjectsQueryValidator());

        var error = await Assert.ThrowsAsync<ValidationException>(async () =>
            await behavior.Handle(
                new ListProjectsQuery(PageNumber: 1, PageSize: 1000),
                Reached<ListProjectsQuery, ProjectListItemDto>,
                CancellationToken.None));

        // Naming the field is the difference between a usable 400 and an opaque one.
        Assert.Contains(error.Errors, e => e.PropertyName == nameof(ListProjectsQuery.PageSize));
    }

    [Fact]
    public async Task ListProjectActivity_OutOfBoundsPageNumber_IsRejectedByThePipeline()
    {
        var behavior = Behavior<ListProjectActivityQuery, ProjectActivityLogDto>(
            new ListProjectActivityQueryValidator());

        var error = await Assert.ThrowsAsync<ValidationException>(async () =>
            await behavior.Handle(
                new ListProjectActivityQuery(Guid.NewGuid(), PageNumber: 0, PageSize: 20),
                Reached<ListProjectActivityQuery, ProjectActivityLogDto>,
                CancellationToken.None));

        Assert.Contains(error.Errors, e => e.PropertyName == nameof(ListProjectActivityQuery.PageNumber));
    }

    [Fact]
    public async Task OverflowingPageCombination_IsRejectedBeforeTheQueryRuns()
    {
        var behavior = Behavior<ListProjectsQuery, ProjectListItemDto>(new ListProjectsQueryValidator());
        var reachedHandler = false;

        await Assert.ThrowsAsync<ValidationException>(async () =>
            await behavior.Handle(
                new ListProjectsQuery(PageNumber: int.MaxValue, PageSize: 100),
                (_, _) =>
                {
                    reachedHandler = true;
                    return Reached<ListProjectsQuery, ProjectListItemDto>(default!, default);
                },
                CancellationToken.None));

        Assert.False(reachedHandler);
    }

    // The other half of the contract: a request inside the bounds still reaches its handler untouched. The
    // handlers themselves are not modified by this change, so what needs proving is that the added validators
    // do not start rejecting traffic that used to work.
    [Theory]
    [InlineData(1, 20)]
    [InlineData(2, 100)]
    [InlineData(5, 1)]
    public async Task InBoundsPaging_ReachesTheHandler(int pageNumber, int pageSize)
    {
        var behavior = Behavior<ListProjectsQuery, ProjectListItemDto>(new ListProjectsQueryValidator());
        var reachedHandler = false;

        var result = await behavior.Handle(
            new ListProjectsQuery(PageNumber: pageNumber, PageSize: pageSize),
            (_, _) =>
            {
                reachedHandler = true;
                return Reached<ListProjectsQuery, ProjectListItemDto>(default!, default);
            },
            CancellationToken.None);

        Assert.True(reachedHandler);
        Assert.True(result.IsSuccess);
    }
}
