using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Domain.Common;

namespace Talim.Erp.Srm.Application.Features.Interactions.Mappers;

/// <summary>
/// A log row flattened to what the feed's merge needs, so five differently-shaped aggregates can be ordered
/// against each other.
/// <para>
/// The shape of an intermediate step rather than of anything published: it exists between reading the five logs
/// and resolving names over the merged page, and no caller outside the feature sees it.
/// </para>
/// </summary>
internal sealed record InteractionRow(
    SrmModule EntityType,
    Guid EntityId,
    Guid Id,
    string Action,
    string Description,
    DateTimeOffset OccurredOnUtc,
    string? CreatedBy);

/// <summary>
/// States the feed's log-to-row projection once rather than once per log.
/// <para>
/// Every field but one comes off <see cref="IActivityLogEntry"/>, which is what the five logs share. The
/// exception is the parent id, which is the single column they do not share, so it arrives as an argument and
/// stays visible at each call site — that column is the whole of what the five branches differ by, and hiding it
/// behind the interface would make them read as identical when they are not.
/// </para>
/// </summary>
internal static class InteractionMappers
{
    public static InteractionRow ToRow(IActivityLogEntry log, SrmModule entityType, Guid entityId) => new(
        entityType,
        entityId,
        log.Id,
        log.Action,
        log.Description,
        log.OccurredOnUtc,
        log.CreatedBy);
}
