using System.Text.Json;
using Ardalis.Result;
using FastEndpoints;
using Mediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Talim.Erp.ApiContracts.Srm.Constants;
using Talim.Erp.ApiContracts.Srm.Responses;
using Talim.Erp.Identity.Abstractions.Authorization;
using Talim.Erp.Srm.Api.Endpoints.Me;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Me.Queries.GetMeCalendar;
using Talim.Erp.Srm.Infrastructure.Authorization;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The calendar endpoint's own decisions: the readable modules it resolves from the caller's permissions, how it
/// binds the window, the 400 arm, and the wire shape. The handler is stubbed.
/// </summary>
public class MeCalendarEndpointTests
{
    private static readonly DateTimeOffset From = new(2026, 11, 30, 21, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset To = new(2026, 12, 31, 21, 0, 0, TimeSpan.Zero);
    private const string Window = "?from=2026-11-30T21:00:00Z&to=2026-12-31T21:00:00Z";

    private readonly Mock<IMediator> _mediator = new();
    private readonly Mock<ICurrentUserPermissions> _permissions = new();
    private GetMeCalendarQuery? _sent;

    private void Grant(params string[] permissions) =>
        _permissions
            .Setup(p => p.GetPermissionsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<string>(permissions, StringComparer.Ordinal));

    private void Returns(Result<MeCalendarDto> result) =>
        _mediator
            .Setup(m => m.Send(It.IsAny<GetMeCalendarQuery>(), It.IsAny<CancellationToken>()))
            .Callback((IRequest<Result<MeCalendarDto>> q, CancellationToken _) => _sent = (GetMeCalendarQuery)q)
            .Returns(ValueTask.FromResult(result));

    private GetMeCalendarEndpoint Endpoint(string queryString) =>
        Factory.Create<GetMeCalendarEndpoint>(
            ctx => ctx.Request.QueryString = new QueryString(queryString),
            _mediator.Object,
            _permissions.Object);

    private static MeCalendarDto Empty => new(From, To, []);

    [Fact]
    public async Task The_readable_modules_come_from_the_read_permissions()
    {
        Grant(SrmPermissions.Access, SrmPermissions.Tasks.Read, SrmPermissions.Campaigns.Read);
        Returns(Result<MeCalendarDto>.Success(Empty));

        await Endpoint(Window).ExecuteAsync(CancellationToken.None);

        Assert.NotNull(_sent);
        Assert.Equal(
            [SrmModule.Campaigns, SrmModule.Tasks],
            _sent.ReadableModules.OrderBy(m => m.Value).ToArray());
    }

    [Fact]
    public async Task Manage_alone_does_not_make_a_module_readable()
    {
        Grant(SrmPermissions.Access, SrmPermissions.Tasks.Read, SrmPermissions.Projects.Manage,
            SrmPermissions.Campaigns.Manage);
        Returns(Result<MeCalendarDto>.Success(Empty));

        await Endpoint(Window).ExecuteAsync(CancellationToken.None);

        Assert.NotNull(_sent);
        Assert.Equal([SrmModule.Tasks], _sent.ReadableModules.ToArray());
    }

    [Fact]
    public async Task The_window_is_bound_from_the_query_string()
    {
        Grant(SrmPermissions.Access);
        Returns(Result<MeCalendarDto>.Success(Empty));

        await Endpoint(Window).ExecuteAsync(CancellationToken.None);

        Assert.Equal(From, _sent!.From);
        Assert.Equal(To, _sent.To);
    }

    /// <summary>A missing bound reaches the query as null — not <c>default</c>, which would be a real (and very
    /// wide) instant — so the validator, not the binder, refuses it.</summary>
    [Fact]
    public async Task A_missing_bound_reaches_the_query_as_null()
    {
        Grant(SrmPermissions.Access);
        Returns(Result<MeCalendarDto>.Success(Empty));

        await Endpoint("?from=2026-11-30T21:00:00Z").ExecuteAsync(CancellationToken.None);

        Assert.Equal(From, _sent!.From);
        Assert.Null(_sent.To);
    }

    [Fact]
    public async Task A_validation_failure_is_a_400_validation_problem()
    {
        Grant(SrmPermissions.Access);
        Returns(Result<MeCalendarDto>.Invalid(
            new ValidationError { Identifier = "To", ErrorMessage = "'To' must not be empty." }));

        var result = await Endpoint("?from=2026-11-30T21:00:00Z").ExecuteAsync(CancellationToken.None);

        var problem = Assert.IsType<ValidationProblem>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, problem.StatusCode);
    }

    [Fact]
    public async Task Ok_maps_the_window_and_every_item()
    {
        Grant(SrmPermissions.Access, SrmPermissions.Tasks.Read);
        var id = Guid.NewGuid();
        Returns(Result<MeCalendarDto>.Success(new MeCalendarDto(From, To,
        [
            new MeCalendarItemDto(MeCalendarItemKind.Task, id, "Call partner", From.AddDays(2),
                MeCalendarDateKind.Due, "InProgress", false, "High", false, null),
        ])));

        var result = await Endpoint(Window).ExecuteAsync(CancellationToken.None);

        var ok = Assert.IsType<Ok<MeCalendarResponse>>(result.Result);
        Assert.Equal(From, ok.Value!.From);
        Assert.Equal(To, ok.Value.To);
        var item = Assert.Single(ok.Value.Items);
        Assert.Equal(new MeCalendarItemResponse(
            "task", id, "Call partner", From.AddDays(2), "due", "InProgress", false, "High", false, null), item);
    }

    /// <summary>The wire contract the dashboard reads: camelCase names, lowercase kind values, and the
    /// task-/project-only members present as null rather than omitted.</summary>
    [Fact]
    public void The_wire_shape_matches_the_contract()
    {
        var response = new MeCalendarResponse(From, To,
        [
            new MeCalendarItemResponse(
                "project", Guid.Empty, "Water wells", To, "end", "InProgress", true, null, null, false),
        ]);

        var json = JsonSerializer.Serialize(response, new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.Equal(
            "{\"from\":\"2026-11-30T21:00:00+00:00\",\"to\":\"2026-12-31T21:00:00+00:00\",\"items\":[{"
            + "\"kind\":\"project\",\"id\":\"00000000-0000-0000-0000-000000000000\",\"title\":\"Water wells\","
            + "\"date\":\"2026-12-31T21:00:00+00:00\",\"dateKind\":\"end\",\"status\":\"InProgress\","
            + "\"isOverdue\":true,\"priority\":null,\"isBlocked\":null,\"isPaused\":false}]}",
            json);
    }

    [Fact]
    public void The_route_sits_under_me()
    {
        Assert.Equal("/api/srm/me/calendar", SrmApiRoutes.MeCalendar);
    }
}
