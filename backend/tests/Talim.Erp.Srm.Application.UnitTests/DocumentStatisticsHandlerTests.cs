using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Srm.Api.Endpoints.Documents;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Documents.Queries.GetDocumentStatistics;
using Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Aggregates;
using Talim.Erp.Srm.Domain.Documents.Enums;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// What the handler adds on top of the repository's raw counts — the five owner-kind members in declared order,
/// the two open axes ordered by count, and the content type carried as stored — and what the endpoint does with
/// a request, which is to read nothing off it.
/// </summary>
public class DocumentStatisticsHandlerTests
{
    private static readonly Guid Contract = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Report = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private readonly Mock<IDocumentRepository> _repository = new();
    private readonly Mock<IDocumentTypeRepository> _documentTypes = new();

    private GetDocumentStatisticsQueryHandler Handler(DocumentStatisticCounts counts)
    {
        _repository.Setup(r => r.GetStatisticsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(counts);
        _documentTypes
            .Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
            [
                Named(DocumentType.Create("Contract"), Contract),
                Named(DocumentType.Create("Report"), Report),
            ]);

        return new GetDocumentStatisticsQueryHandler(_repository.Object, _documentTypes.Object);
    }

    /// <summary>Catalogue ids are database-assigned, so a fake needs the id forced to a known value.</summary>
    private static T Named<T>(T row, Guid id)
    {
        typeof(T).GetProperty("Id")!.SetValue(row, id);
        return row;
    }

    private static DocumentStatisticCounts Counts(
        int total = 0,
        int deleted = 0,
        long totalSizeBytes = 0,
        IReadOnlyDictionary<Guid, int>? byType = null,
        IReadOnlyDictionary<string, int>? byContentType = null,
        IReadOnlyDictionary<DocumentOwnerKind, int>? byOwnerKind = null) =>
        new(total, deleted, totalSizeBytes,
            byType ?? new Dictionary<Guid, int>(),
            byContentType ?? new Dictionary<string, int>(),
            byOwnerKind ?? new Dictionary<DocumentOwnerKind, int>());

    [Fact]
    public async Task All_five_owner_kinds_are_returned_in_declared_order()
    {
        var handler = Handler(Counts(
            total: 9,
            byOwnerKind: new Dictionary<DocumentOwnerKind, int>
            {
                [DocumentOwnerKind.Partner] = 4,
                [DocumentOwnerKind.Project] = 5,
            }));

        var result = await handler.Handle(new GetDocumentStatisticsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            ["Partner", "Campaign", "Project", "Contact", "Task"],
            result.Value.ByOwnerKind.Select(b => b.Id));
        Assert.Equal([4, 0, 5, 0, 0], result.Value.ByOwnerKind.Select(b => b.Count));
    }

    [Fact]
    public async Task Content_types_are_carried_as_stored_and_ordered_by_count()
    {
        var handler = Handler(Counts(
            total: 9,
            byContentType: new Dictionary<string, int>
            {
                ["image/png"] = 3,
                ["application/pdf"] = 6,
            }));

        var result = await handler.Handle(new GetDocumentStatisticsQuery(), CancellationToken.None);

        // The MIME string is both id and name: nothing owns this set, so nothing names it either. A client that
        // wants "PDF" maps it, the way it maps every other name in this capability.
        Assert.Equal(["application/pdf", "image/png"], result.Value.ByContentType.Select(b => b.Id));
        Assert.Equal(["application/pdf", "image/png"], result.Value.ByContentType.Select(b => b.Name));
        Assert.Equal([6, 3], result.Value.ByContentType.Select(b => b.Count));
    }

    [Fact]
    public async Task Catalogue_axis_is_named_and_ordered_by_count()
    {
        var handler = Handler(Counts(
            total: 9,
            byType: new Dictionary<Guid, int> { [Contract] = 3, [Report] = 6 }));

        var result = await handler.Handle(new GetDocumentStatisticsQuery(), CancellationToken.None);

        Assert.Equal(["Report", "Contract"], result.Value.ByType.Select(b => b.Name));
        Assert.Equal([6, 3], result.Value.ByType.Select(b => b.Count));
    }

    [Fact]
    public async Task Deleted_and_the_size_sum_pass_through_untouched()
    {
        var handler = Handler(Counts(total: 3120, deleted: 84, totalSizeBytes: 8_419_234_567));

        var result = await handler.Handle(new GetDocumentStatisticsQuery(), CancellationToken.None);

        Assert.Equal(3120, result.Value.Total);
        Assert.Equal(84, result.Value.Deleted);
        // Comfortably past int: the sum has to be long all the way through.
        Assert.Equal(8_419_234_567, result.Value.TotalSizeBytes);
    }

    [Fact]
    public async Task An_empty_library_still_returns_every_owner_kind()
    {
        var handler = Handler(Counts());

        var result = await handler.Handle(new GetDocumentStatisticsQuery(), CancellationToken.None);

        Assert.Equal(0, result.Value.Total);
        Assert.Equal(5, result.Value.ByOwnerKind.Count);
        Assert.Empty(result.Value.ByType);
        Assert.Empty(result.Value.ByContentType);
    }

    // ── Endpoint ──────────────────────────────────────────────────────────────

    private static readonly DocumentStatisticsDto Statistics = new(
        Total: 3120,
        Deleted: 84,
        TotalSizeBytes: 8_419_234_567,
        ByType: [new("11111111-1111-1111-1111-111111111111", "Contract", 3120)],
        ByContentType: [new("application/pdf", "application/pdf", 2100)],
        ByOwnerKind:
        [
            new("Partner", "Partner", 3120),
            new("Campaign", "Campaign", 0),
            new("Project", "Project", 0),
            new("Contact", "Contact", 0),
            new("Task", "Task", 0),
        ]);

    private static GetDocumentStatisticsEndpoint Endpoint(string queryString)
    {
        var mediator = new Mock<IMediator>();
        mediator
            .Setup(m => m.Send(
                It.IsAny<IRequest<Result<DocumentStatisticsDto>>>(), It.IsAny<CancellationToken>()))
            .Returns(ValueTask.FromResult(Result<DocumentStatisticsDto>.Success(Statistics)));

        return Factory.Create<GetDocumentStatisticsEndpoint>(
            ctx => ctx.Request.QueryString = new QueryString(queryString), mediator.Object);
    }

    [Fact]
    public async Task A_bare_request_returns_every_member_of_the_response()
    {
        var result = await Endpoint("").ExecuteAsync(CancellationToken.None);

        var ok = Assert.IsType<Ok<DocumentStatisticsResponse>>(result.Result);
        Assert.NotNull(ok.Value);
        Assert.Equal(3120, ok.Value.Total);
        Assert.Equal(84, ok.Value.Deleted);
        Assert.Equal(8_419_234_567, ok.Value.TotalSizeBytes);
        Assert.Equal("application/pdf", Assert.Single(ok.Value.ByContentType).Id);
        Assert.Equal(5, ok.Value.ByOwnerKind.Count);
    }

    [Fact]
    public async Task Filter_and_paging_parameters_are_ignored_not_rejected()
    {
        var withParameters = await Endpoint(
                "?search=contract&documentTypeIds=" + Guid.NewGuid() + "&uploadedByUserIds=" + Guid.NewGuid()
                + "&createdFrom=2026-01-01&pageNumber=3&pageSize=50")
            .ExecuteAsync(CancellationToken.None);

        var bare = await Endpoint("").ExecuteAsync(CancellationToken.None);

        var withParametersOk = Assert.IsType<Ok<DocumentStatisticsResponse>>(withParameters.Result);
        var bareOk = Assert.IsType<Ok<DocumentStatisticsResponse>>(bare.Result);
        Assert.NotNull(withParametersOk.Value);
        Assert.NotNull(bareOk.Value);

        Assert.Equal(bareOk.Value.Total, withParametersOk.Value.Total);
        Assert.Equal(bareOk.Value.TotalSizeBytes, withParametersOk.Value.TotalSizeBytes);
        Assert.Equal(bareOk.Value.ByOwnerKind, withParametersOk.Value.ByOwnerKind);
    }

    [Fact]
    public void The_route_is_a_literal_sibling_of_the_list_and_cannot_be_read_as_an_id()
    {
        Assert.Equal($"{DocumentApiRoutes.Base}/statistics", DocumentApiRoutes.Statistics);
        Assert.DoesNotContain("{", DocumentApiRoutes.Statistics, StringComparison.Ordinal);

        Assert.Contains("{id:guid}", DocumentApiRoutes.Update, StringComparison.Ordinal);
        Assert.Contains("{id:guid}", DocumentApiRoutes.Delete, StringComparison.Ordinal);
        Assert.Contains("{id:guid}", DocumentApiRoutes.Content, StringComparison.Ordinal);
    }
}
