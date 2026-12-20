using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Interactions.Queries.GetInteractionActions;

/// <summary>
/// Reads each log's distinct action codes and folds them into one vocabulary, each code naming the entity types
/// that record it.
/// <para>
/// Composed per log, like the feed and the overview before it — the module's established answer to reading
/// across aggregates. Here the merge is trivial whatever the tables hold: five short lists of strings.
/// </para>
/// <para>
/// Sorted by code. Nothing about the data implies an order — these are labels, not a sequence — so alphabetical
/// is the one that is stable and explicable. Without it, <c>DISTINCT</c> returns whatever the scan produced,
/// which can differ between requests over the same rows and would reshuffle a control built from it.
/// </para>
/// </summary>
public sealed class GetInteractionActionsQueryHandler(
    IPartnerActivityLogRepository partnerLogs,
    IContactActivityLogRepository contactLogs,
    ICampaignActivityLogRepository campaignLogs,
    IProjectActivityLogRepository projectLogs,
    ITaskActivityLogRepository taskLogs)
    : IRequestHandler<GetInteractionActionsQuery, Result<IReadOnlyList<InteractionActionDto>>>
{
    private readonly IPartnerActivityLogRepository _partnerLogs = partnerLogs;
    private readonly IContactActivityLogRepository _contactLogs = contactLogs;
    private readonly ICampaignActivityLogRepository _campaignLogs = campaignLogs;
    private readonly IProjectActivityLogRepository _projectLogs = projectLogs;
    private readonly ITaskActivityLogRepository _taskLogs = taskLogs;

    public async ValueTask<Result<IReadOnlyList<InteractionActionDto>>> Handle(
        GetInteractionActionsQuery request, CancellationToken cancellationToken)
    {
        // Insertion-ordered on the type, so the types under a code read in the module order SrmModule declares
        // rather than in whichever order the logs were queried — a detail nobody would notice as a bug and
        // everybody would notice as a jitter.
        var byAction = new Dictionary<string, List<SrmModule>>(StringComparer.Ordinal);

        await CollectAsync(SrmModule.Partners, _partnerLogs.ListDistinctActionsAsync, byAction, cancellationToken);
        await CollectAsync(SrmModule.Contacts, _contactLogs.ListDistinctActionsAsync, byAction, cancellationToken);
        await CollectAsync(SrmModule.Campaigns, _campaignLogs.ListDistinctActionsAsync, byAction, cancellationToken);
        await CollectAsync(SrmModule.Projects, _projectLogs.ListDistinctActionsAsync, byAction, cancellationToken);
        await CollectAsync(SrmModule.Tasks, _taskLogs.ListDistinctActionsAsync, byAction, cancellationToken);

        IReadOnlyList<InteractionActionDto> actions = byAction
            .OrderBy(entry => entry.Key, StringComparer.Ordinal)
            .Select(entry => new InteractionActionDto(
                entry.Key,
                entry.Value.OrderBy(module => module.Value).Select(module => module.Name).ToList()))
            .ToList();

        return Result<IReadOnlyList<InteractionActionDto>>.Success(actions);
    }

    /// <summary>
    /// Folds one log's codes into the shared map, recording that this entity type holds each of them.
    /// <para>
    /// A log holding no rows contributes nothing and is not an error — that is the ordinary state of a fresh
    /// environment, and of Notes and Documents until their logs exist.
    /// </para>
    /// </summary>
    private static async Task CollectAsync(
        SrmModule entityType,
        Func<CancellationToken, Task<IReadOnlyList<string>>> read,
        Dictionary<string, List<SrmModule>> byAction,
        CancellationToken cancellationToken)
    {
        foreach (var action in await read(cancellationToken))
        {
            if (!byAction.TryGetValue(action, out var types))
            {
                types = [];
                byAction[action] = types;
            }

            // Guarded even though the source is DISTINCT per log: the guard is about one type appearing twice
            // under a code, and the day a sixth log is added by copy-paste is the day that becomes possible.
            if (!types.Contains(entityType))
            {
                types.Add(entityType);
            }
        }
    }
}
