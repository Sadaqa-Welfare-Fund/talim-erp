using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Api.Endpoints.Notes;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Notes.Queries.GetNoteStatistics;
using Talim.Erp.Srm.Domain.Notes.Enums;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// What the handler adds on top of the repository's raw counts — the five owner-kind members in declared order,
/// with the empty ones filled in — and what the endpoint does with a request, which is to read nothing off it.
/// </summary>
public class NoteStatisticsHandlerTests
{
    private readonly Mock<INoteRepository> _repository = new();

    private GetNoteStatisticsQueryHandler Handler(NoteStatisticCounts counts)
    {
        _repository.Setup(r => r.GetStatisticsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(counts);
        return new GetNoteStatisticsQueryHandler(_repository.Object);
    }

    private static NoteStatisticCounts Counts(
        int total = 0, int retracted = 0, IReadOnlyDictionary<NoteOwnerKind, int>? byOwnerKind = null) =>
        new(total, retracted, byOwnerKind ?? new Dictionary<NoteOwnerKind, int>());

    [Fact]
    public async Task All_five_owner_kinds_are_returned_in_declared_order()
    {
        var handler = Handler(Counts(
            total: 9,
            byOwnerKind: new Dictionary<NoteOwnerKind, int>
            {
                [NoteOwnerKind.Partner] = 4,
                [NoteOwnerKind.Project] = 5,
            }));

        var result = await handler.Handle(new GetNoteStatisticsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        // Five, not four — a note can be written against a task, which is why this axis has its own enum rather
        // than sharing the task one.
        Assert.Equal(
            ["Partner", "Campaign", "Project", "Contact", "Task"],
            result.Value.ByOwnerKind.Select(b => b.Id));
        Assert.Equal([4, 0, 5, 0, 0], result.Value.ByOwnerKind.Select(b => b.Count));
        Assert.Equal(result.Value.Total, result.Value.ByOwnerKind.Sum(b => b.Count));
    }

    [Fact]
    public async Task Retracted_passes_through_and_stays_out_of_the_total()
    {
        var handler = Handler(Counts(
            total: 1240,
            retracted: 37,
            byOwnerKind: new Dictionary<NoteOwnerKind, int> { [NoteOwnerKind.Partner] = 1240 }));

        var result = await handler.Handle(new GetNoteStatisticsQuery(), CancellationToken.None);

        Assert.Equal(1240, result.Value.Total);
        Assert.Equal(37, result.Value.Retracted);
        // The invariant the hidden-row rule protects: the partition still sums to the total, and the retracted
        // count takes no part in that arithmetic.
        Assert.Equal(result.Value.Total, result.Value.ByOwnerKind.Sum(b => b.Count));
    }

    [Fact]
    public async Task An_empty_module_still_returns_every_member()
    {
        var handler = Handler(Counts());

        var result = await handler.Handle(new GetNoteStatisticsQuery(), CancellationToken.None);

        Assert.Equal(0, result.Value.Total);
        Assert.Equal(0, result.Value.Retracted);
        Assert.Equal(5, result.Value.ByOwnerKind.Count);
        Assert.All(result.Value.ByOwnerKind, b => Assert.Equal(0, b.Count));
    }

    // ── Endpoint ──────────────────────────────────────────────────────────────

    private static readonly NoteStatisticsDto Statistics = new(
        Total: 1240,
        Retracted: 37,
        ByOwnerKind:
        [
            new("Partner", "Partner", 500),
            new("Campaign", "Campaign", 120),
            new("Project", "Project", 380),
            new("Contact", "Contact", 190),
            new("Task", "Task", 50),
        ]);

    private static GetNoteStatisticsEndpoint Endpoint(string queryString)
    {
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(
                It.IsAny<IRequest<Result<NoteStatisticsDto>>>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.FromResult(Result<NoteStatisticsDto>.Success(Statistics)));

        return Factory.Create<GetNoteStatisticsEndpoint>(
            ctx => ctx.Request.QueryString = new QueryString(queryString), mediator.Object);
    }

    [Fact]
    public async Task A_bare_request_returns_every_member_of_the_response()
    {
        var result = await Endpoint("").ExecuteAsync(CancellationToken.None);

        var ok = Assert.IsType<Ok<NoteStatisticsResponse>>(result.Result);
        Assert.NotNull(ok.Value);
        Assert.Equal(1240, ok.Value.Total);
        Assert.Equal(37, ok.Value.Retracted);
        Assert.Equal(
            ["Partner", "Campaign", "Project", "Contact", "Task"], ok.Value.ByOwnerKind.Select(b => b.Id));
    }

    [Fact]
    public async Task Filter_and_paging_parameters_are_ignored_not_rejected()
    {
        var withParameters = await Endpoint(
                "?search=visit&authorUserIds=" + Guid.NewGuid() + "&partnerIds=" + Guid.NewGuid()
                + "&createdFrom=2026-01-01&pageNumber=3&pageSize=50")
            .ExecuteAsync(CancellationToken.None);

        var bare = await Endpoint("").ExecuteAsync(CancellationToken.None);

        var withParametersOk = Assert.IsType<Ok<NoteStatisticsResponse>>(withParameters.Result);
        var bareOk = Assert.IsType<Ok<NoteStatisticsResponse>>(bare.Result);
        Assert.NotNull(withParametersOk.Value);
        Assert.NotNull(bareOk.Value);

        Assert.Equal(bareOk.Value.Total, withParametersOk.Value.Total);
        Assert.Equal(bareOk.Value.Retracted, withParametersOk.Value.Retracted);
        Assert.Equal(bareOk.Value.ByOwnerKind, withParametersOk.Value.ByOwnerKind);
    }

    [Fact]
    public void The_route_is_a_literal_sibling_of_the_list_and_cannot_be_read_as_an_id()
    {
        Assert.Equal($"{NoteApiRoutes.Base}/statistics", NoteApiRoutes.Statistics);
        Assert.DoesNotContain("{", NoteApiRoutes.Statistics, StringComparison.Ordinal);

        // Notes has no Get route — Delete is the only id-bearing one, and it is what `statistics` had to be kept
        // clear of.
        Assert.Contains("{id:guid}", NoteApiRoutes.Delete, StringComparison.Ordinal);
    }
}
