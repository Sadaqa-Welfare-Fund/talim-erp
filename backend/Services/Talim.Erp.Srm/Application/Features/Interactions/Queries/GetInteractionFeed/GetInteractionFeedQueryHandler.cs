using Ardalis.Result;
using Ardalis.SmartEnum;
using Mediator;
using Talim.Erp.SharedKernel.Repositories;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Interactions.Mappers;
using Talim.Erp.Srm.Domain.Common;

namespace Talim.Erp.Srm.Application.Features.Interactions.Queries.GetInteractionFeed;

/// <summary>
/// Composes the activity logs into one feed by reading each and merging, rather than by querying across their
/// tables — the shape <c>GetSrmOverviewQueryHandler</c> established for reading across aggregates in this module.
/// <para>
/// <strong>Each log contributes its top <c>pageNumber × pageSize</c> rows, not its page N.</strong> This is the
/// one thing here that is easy to get wrong and impossible to notice afterwards. Global rows 41–60 could all
/// come from a single log, so every log has to offer its top 60 for the merge to pick from; asking each for
/// <em>its</em> rows 41–60 returns a page that looks right and silently omits rows. The bound is why the
/// cross-parent read takes a count instead of a page, and why the query caps how deep a caller may go.
/// </para>
/// <para>
/// Sequential, like the overview and for the same reason: EF's <c>DbContext</c> is not thread-safe, so running
/// these concurrently would need a scope each — real complexity for tens of milliseconds on a screen nobody
/// watches a spinner on.
/// </para>
/// <para>
/// Both name resolutions run over the merged <em>page</em>, never over everything fetched. The merge may discard
/// nine rows in ten; resolving before it would pay for names nobody reads.
/// </para>
/// </summary>
public sealed class GetInteractionFeedQueryHandler(
    IPartnerActivityLogRepository partnerLogs,
    IContactActivityLogRepository contactLogs,
    ICampaignActivityLogRepository campaignLogs,
    IProjectActivityLogRepository projectLogs,
    ITaskActivityLogRepository taskLogs,
    IActivityActorNameResolver actors,
    IInteractionEntityNameResolver entities)
    : IRequestHandler<GetInteractionFeedQuery, Result<PaginationResult<InteractionFeedItemDto>>>
{
    private readonly IPartnerActivityLogRepository _partnerLogs = partnerLogs;
    private readonly IContactActivityLogRepository _contactLogs = contactLogs;
    private readonly ICampaignActivityLogRepository _campaignLogs = campaignLogs;
    private readonly IProjectActivityLogRepository _projectLogs = projectLogs;
    private readonly ITaskActivityLogRepository _taskLogs = taskLogs;
    private readonly IActivityActorNameResolver _actors = actors;
    private readonly IInteractionEntityNameResolver _entities = entities;

    public async ValueTask<Result<PaginationResult<InteractionFeedItemDto>>> Handle(
        GetInteractionFeedQuery request, CancellationToken cancellationToken)
    {
        var filter = new ActivityFeedFilter(request.From, request.To, request.ActorUserId, request.Action);

        // Absent or empty means every type. A type named here is a log read; a type left out is a log not
        // touched — which is what makes filtering by module cheaper than filtering the merged result.
        var requested = request.EntityTypes is { Count: > 0 }
            ? request.EntityTypes
            : SmartEnum<SrmModule>.List;

        var rows = new List<InteractionRow>();
        var totalCount = 0;

        foreach (var entityType in requested.Distinct())
        {
            // Notes and Documents are members of SrmModule and keep no activity log yet. They contribute
            // nothing and cost nothing; when they gain logs they gain a branch here and no contract changes.
            if (entityType == SrmModule.Partners)
            {
                rows.AddRange((await _partnerLogs.ListRecentAsync(filter, request.RowsPerLog, cancellationToken))
                    .Select(log => InteractionMappers.ToRow(log, entityType, log.PartnerId)));
                totalCount += await _partnerLogs.CountRecentAsync(filter, cancellationToken);
            }
            else if (entityType == SrmModule.Contacts)
            {
                rows.AddRange((await _contactLogs.ListRecentAsync(filter, request.RowsPerLog, cancellationToken))
                    .Select(log => InteractionMappers.ToRow(log, entityType, log.ContactId)));
                totalCount += await _contactLogs.CountRecentAsync(filter, cancellationToken);
            }
            else if (entityType == SrmModule.Campaigns)
            {
                rows.AddRange((await _campaignLogs.ListRecentAsync(filter, request.RowsPerLog, cancellationToken))
                    .Select(log => InteractionMappers.ToRow(log, entityType, log.CampaignId)));
                totalCount += await _campaignLogs.CountRecentAsync(filter, cancellationToken);
            }
            else if (entityType == SrmModule.Projects)
            {
                rows.AddRange((await _projectLogs.ListRecentAsync(filter, request.RowsPerLog, cancellationToken))
                    .Select(log => InteractionMappers.ToRow(log, entityType, log.ProjectId)));
                totalCount += await _projectLogs.CountRecentAsync(filter, cancellationToken);
            }
            else if (entityType == SrmModule.Tasks)
            {
                rows.AddRange((await _taskLogs.ListRecentAsync(filter, request.RowsPerLog, cancellationToken))
                    .Select(log => InteractionMappers.ToRow(log, entityType, log.TaskId)));
                totalCount += await _taskLogs.CountRecentAsync(filter, cancellationToken);
            }
        }

        // The merge. Same ordering each log applied to itself, so a global order exists at all — and the id
        // tiebreak carries over, which is what stops rows written in one transaction from drifting between
        // pages.
        var page = rows
            .OrderByDescending(row => row.OccurredOnUtc)
            .ThenByDescending(row => row.Id)
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToList();

        var actorNames = await _actors.ResolveForListAsync(page.Select(row => row.CreatedBy), cancellationToken);
        var entityNames = await _entities.ResolveAsync(
            page.Select(row => new InteractionEntityReference(row.EntityType, row.EntityId)), cancellationToken);

        IReadOnlyCollection<InteractionFeedItemDto> items = page
            .Select(row => new InteractionFeedItemDto(
                row.Id,
                row.EntityType.Name,
                row.EntityId,
                entityNames.NameFor(row.EntityType, row.EntityId),
                row.Action,
                row.Description,
                row.OccurredOnUtc,
                actorNames.ActorFor(row.CreatedBy)))
            .ToList();

        return Result<PaginationResult<InteractionFeedItemDto>>.Success(
            new PaginationResult<InteractionFeedItemDto>(
                items, totalCount, request.PageNumber, request.PageSize));
    }
}
