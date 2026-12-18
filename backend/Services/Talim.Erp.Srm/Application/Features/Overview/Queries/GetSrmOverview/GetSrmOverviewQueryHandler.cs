using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Campaigns.Queries.GetCampaignStatistics;
using Talim.Erp.Srm.Application.Features.Contacts.Queries.GetContactStatistics;
using Talim.Erp.Srm.Application.Features.Documents.Queries.GetDocumentStatistics;
using Talim.Erp.Srm.Application.Features.Notes.Queries.GetNoteStatistics;
using Talim.Erp.Srm.Application.Features.Partners.Queries.GetPartnerStatistics;
using Talim.Erp.Srm.Application.Features.Projects.Queries.GetProjectStatistics;
using Talim.Erp.Srm.Application.Features.Tasks.Queries.GetTaskStatistics;

namespace Talim.Erp.Srm.Application.Features.Overview.Queries.GetSrmOverview;

public sealed class GetSrmOverviewQueryHandler(IMediator mediator, TimeProvider timeProvider)
    : IRequestHandler<GetSrmOverviewQuery, Result<SrmOverviewDto>>
{
    private readonly IMediator _mediator = mediator;
    private readonly TimeProvider _timeProvider = timeProvider;

    public async ValueTask<Result<SrmOverviewDto>> Handle(
        GetSrmOverviewQuery request, CancellationToken cancellationToken)
    {
        // One clock read for the whole composite. Both clock-dependent modules receive this instant, so
        // `projects.delayed` and `tasks.overdue` in the same payload describe the same moment — and it is the
        // moment published, so either number can be reproduced from the response alone. Letting each module read
        // its own would differ by microseconds and leave neither reproducible.
        var generatedAt = _timeProvider.GetUtcNow();

        var modules = request.Modules;

        // Only what was asked for is dispatched. Fetching a module and dropping it would look identical from
        // outside and save nothing — with roughly forty round-trips behind a full sweep, the selection is the
        // point. Sequential: EF's DbContext is not thread-safe, so running these concurrently would need a scope
        // each, which is real complexity for tens of milliseconds on the least latency-sensitive endpoint here.
        var campaigns = await DispatchAsync(
            modules, SrmModule.Campaigns, new GetCampaignStatisticsQuery(), cancellationToken);
        var partners = await DispatchAsync(
            modules, SrmModule.Partners, new GetPartnerStatisticsQuery(), cancellationToken);
        var contacts = await DispatchAsync(
            modules, SrmModule.Contacts, new GetContactStatisticsQuery(), cancellationToken);
        var projects = await DispatchAsync(
            modules, SrmModule.Projects, new GetProjectStatisticsQuery(generatedAt), cancellationToken);
        var tasks = await DispatchAsync(
            modules, SrmModule.Tasks, new GetTaskStatisticsQuery(generatedAt), cancellationToken);
        var notes = await DispatchAsync(
            modules, SrmModule.Notes, new GetNoteStatisticsQuery(), cancellationToken);
        var documents = await DispatchAsync(
            modules, SrmModule.Documents, new GetDocumentStatisticsQuery(), cancellationToken);

        return Result<SrmOverviewDto>.Success(new SrmOverviewDto(
            generatedAt, campaigns, partners, contacts, projects, tasks, notes, documents));
    }

    /// <summary>
    /// Sends a module's own statistics query, or returns null when that module was not selected.
    /// <para>
    /// The composite restates nothing: it reuses the query each module's endpoint uses, so a metric added there
    /// appears here with no change, and the two cannot drift apart in what a number means. A module failing is
    /// left to propagate rather than swallowed into a null — a caller who asked for seven modules and silently
    /// received six would have no way to tell that from six they were entitled to.
    /// </para>
    /// </summary>
    private async Task<TDto?> DispatchAsync<TDto>(
        IReadOnlyCollection<SrmModule> modules,
        SrmModule module,
        IRequest<Result<TDto>> query,
        CancellationToken cancellationToken)
        where TDto : class
    {
        if (!modules.Contains(module))
        {
            return null;
        }

        var result = await _mediator.Send(query, cancellationToken);
        return result.Value;
    }
}
