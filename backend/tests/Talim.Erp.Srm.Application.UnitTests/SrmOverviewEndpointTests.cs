using System.Text.Json;
using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Api.Endpoints.Overview;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Features.Overview.Queries.GetSrmOverview;
using Talim.Erp.Srm.Infrastructure.Authorization;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The composite endpoint: what it dispatches, what it refuses, and what it leaves out. The permission model is
/// the substance here — <c>srm.access</c> opens the endpoint and each module's own read decides its member, so
/// most of these assertions are about which members are absent and why.
/// </summary>
public class SrmOverviewEndpointTests
{
    private static readonly DateTimeOffset GeneratedAt = new(2026, 8, 1, 14, 32, 7, TimeSpan.Zero);

    private readonly Mock<IMediator> _mediator = new();
    private readonly Mock<ICurrentUserPermissions> _permissions = new();

    /// <summary>Grants the named module reads and nothing else.</summary>
    private void Grant(params SrmModule[] modules)
    {
        _permissions
            .Setup(p => p.HasPermissionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string key, CancellationToken _) =>
                modules.Any(m => m.ReadPermission == key));
    }

    private GetSrmOverviewEndpoint Endpoint(string queryString)
    {
        _mediator
            .Setup(m => m.Send(It.IsAny<GetSrmOverviewQuery>(), It.IsAny<CancellationToken>()))
            .Returns((GetSrmOverviewQuery q, CancellationToken _) =>
                ValueTask.FromResult(Result<SrmOverviewDto>.Success(Dto(q.Modules))));

        return Factory.Create<GetSrmOverviewEndpoint>(
            ctx => ctx.Request.QueryString = new QueryString(queryString),
            _mediator.Object,
            _permissions.Object);
    }

    /// <summary>A composite carrying a member for exactly the dispatched modules — what the real handler does,
    /// stubbed so the endpoint's own decisions are what these tests observe.</summary>
    private static SrmOverviewDto Dto(IReadOnlyCollection<SrmModule> modules) => new(
        GeneratedAt,
        modules.Contains(SrmModule.Campaigns) ? new CampaignStatisticsDto(1, []) : null,
        modules.Contains(SrmModule.Partners) ? new PartnerStatisticsDto(1, 0, 0, 0, [], [], [], [], [], []) : null,
        modules.Contains(SrmModule.Contacts) ? new ContactStatisticsDto(1, 0, 0, 0, 0, 0, [], [], [], []) : null,
        modules.Contains(SrmModule.Projects)
            ? new ProjectStatisticsDto(GeneratedAt, 1, 0, 0, 0, 0, [], [], [], [])
            : null,
        modules.Contains(SrmModule.Tasks)
            ? new TaskStatisticsDto(GeneratedAt, 1, 0, 0, [], [], [], [], [])
            : null,
        modules.Contains(SrmModule.Notes) ? new NoteStatisticsDto(1, 0, []) : null,
        modules.Contains(SrmModule.Documents) ? new DocumentStatisticsDto(1, 0, 0, [], [], []) : null);

    private static SrmModule[] AllModules => [.. Ardalis.SmartEnum.SmartEnum<SrmModule>.List];

    [Fact]
    public async Task A_full_reader_gets_every_member()
    {
        Grant(AllModules);

        var result = await Endpoint("").ExecuteAsync(CancellationToken.None);

        var ok = Assert.IsType<Ok<SrmOverviewResponse>>(result.Result);
        Assert.NotNull(ok.Value);
        Assert.Equal(GeneratedAt, ok.Value.GeneratedAt);
        Assert.NotNull(ok.Value.Campaigns);
        Assert.NotNull(ok.Value.Partners);
        Assert.NotNull(ok.Value.Contacts);
        Assert.NotNull(ok.Value.Projects);
        Assert.NotNull(ok.Value.Tasks);
        Assert.NotNull(ok.Value.Notes);
        Assert.NotNull(ok.Value.Documents);
    }

    [Fact]
    public async Task A_selection_dispatches_only_what_was_named()
    {
        Grant(AllModules);

        var result = await Endpoint("?modules=campaigns,notes").ExecuteAsync(CancellationToken.None);

        var ok = Assert.IsType<Ok<SrmOverviewResponse>>(result.Result);
        Assert.NotNull(ok.Value!.Campaigns);
        Assert.NotNull(ok.Value.Notes);
        Assert.Null(ok.Value.Partners);
        Assert.Null(ok.Value.Documents);

        // The selector narrows the work, not just the response: the query carries two modules, so five are never
        // asked. Trimming after fetching would look identical from outside and save nothing.
        _mediator.Verify(
            m => m.Send(It.Is<GetSrmOverviewQuery>(q => q.Modules.Count == 2), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task An_unknown_module_is_rejected_before_anything_runs()
    {
        Grant(AllModules);

        var result = await Endpoint("?modules=campaigns,invoices").ExecuteAsync(CancellationToken.None);

        var problem = Assert.IsType<ProblemHttpResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.StatusCode);
        Assert.Contains("invoices", problem.ProblemDetails.Detail, StringComparison.Ordinal);
        // The valid names are listed: a rejection that does not say what was allowed leaves the caller guessing.
        Assert.Contains("Campaigns", problem.ProblemDetails.Detail, StringComparison.Ordinal);

        _mediator.Verify(
            m => m.Send(It.IsAny<GetSrmOverviewQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task An_unreadable_module_is_absent_when_it_was_not_named()
    {
        Grant(SrmModule.Tasks, SrmModule.Notes);

        var result = await Endpoint("").ExecuteAsync(CancellationToken.None);

        var ok = Assert.IsType<Ok<SrmOverviewResponse>>(result.Result);
        Assert.NotNull(ok.Value!.Tasks);
        Assert.NotNull(ok.Value.Notes);
        // Silently absent: the caller asked for what was available, and partners is not available to them.
        Assert.Null(ok.Value.Partners);
        Assert.Null(ok.Value.Campaigns);
    }

    [Fact]
    public async Task Naming_an_unreadable_module_is_refused()
    {
        Grant(SrmModule.Tasks);

        var result = await Endpoint("?modules=tasks,partners").ExecuteAsync(CancellationToken.None);

        // An explicit request that cannot be honoured is an error, not a gap — a payload quietly lacking the key
        // they typed leaves them debugging their own client.
        Assert.IsType<ForbidHttpResult>(result.Result);
        _mediator.Verify(
            m => m.Send(It.IsAny<GetSrmOverviewQuery>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Access_without_any_module_read_yields_a_timestamp_and_nothing_else()
    {
        Grant();

        var result = await Endpoint("").ExecuteAsync(CancellationToken.None);

        var ok = Assert.IsType<Ok<SrmOverviewResponse>>(result.Result);
        Assert.Equal(GeneratedAt, ok.Value!.GeneratedAt);
        Assert.Null(ok.Value.Campaigns);
        Assert.Null(ok.Value.Tasks);
    }

    [Fact]
    public async Task Casing_does_not_reach_the_payload()
    {
        Grant(AllModules);

        var result = await Endpoint("?modules=TASKS").ExecuteAsync(CancellationToken.None);

        var ok = Assert.IsType<Ok<SrmOverviewResponse>>(result.Result);
        // The member is the typed property, so the key is canonical by construction — this pins that a caller's
        // spelling resolves to the module rather than being rejected or echoed.
        Assert.NotNull(ok.Value!.Tasks);
        Assert.Null(ok.Value.Campaigns);
    }

    [Fact]
    public void An_absent_member_is_omitted_from_the_json_entirely()
    {
        var response = new SrmOverviewResponse(GeneratedAt, Campaigns: new CampaignStatisticsResponse(1, []));

        var json = JsonSerializer.Serialize(response);

        // Absent, not null: a client that branches on presence cannot mistake "not yours to see" for "none
        // exist", and a careless one cannot coerce it to zero.
        Assert.Contains("\"Campaigns\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("Partners", json, StringComparison.Ordinal);
        Assert.DoesNotContain("null", json, StringComparison.Ordinal);
    }

    [Fact]
    public void The_route_sits_under_the_module_rather_than_an_aggregate()
    {
        Assert.Equal("/api/srm/overview", SrmApiRoutes.Overview);
        Assert.DoesNotContain("{", SrmApiRoutes.Overview, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_module_pairs_with_a_read_permission()
    {
        // The pairing is what stops a module being added to the composite without an access rule beside it —
        // which would make it visible to anybody holding srm.access.
        Assert.All(AllModules, module => Assert.False(string.IsNullOrWhiteSpace(module.ReadPermission)));
        Assert.Equal(SrmPermissions.Partners.Read, SrmModule.Partners.ReadPermission);
        Assert.Equal(SrmPermissions.Documents.Read, SrmModule.Documents.ReadPermission);
    }
}
