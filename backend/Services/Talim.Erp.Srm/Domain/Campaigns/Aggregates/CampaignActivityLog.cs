using Ardalis.GuardClauses;
using Talim.Erp.SharedKernel.Common;
using Talim.Erp.Srm.Domain.Common;

namespace Talim.Erp.Srm.Domain.Campaigns.Aggregates;

/// <summary>
/// An append-only entry in a campaign's activity log — one row per Campaign domain event. Written by the event
/// handlers, never mutated. The actor and the write time come from the central audit columns (<c>CreatedBy</c>,
/// <c>CreatedOnUtc</c>), stamped by the interceptor; <see cref="OccurredOnUtc"/> is the moment the logged event
/// occurred, carried from the event so the domain reads no clock.
/// </summary>
public sealed class CampaignActivityLog : AuditableEntity, IAggregateRoot, IActivityLogEntry
{
    /// <summary>Bounds the <see cref="Description"/> column; the factory truncates to it so a composed
    /// description can never overflow. Slice-local — the max guards this log's own column, not a house rule.</summary>
    public const int MaxDescriptionLength = 500;

    private CampaignActivityLog()
    {
    }

    public Guid CampaignId { get; private set; }
    public string Action { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public DateTimeOffset OccurredOnUtc { get; private set; }

    /// <summary>Creates a log entry from an event's data. The description is truncated to the bounded maximum so
    /// no handler has to guard length. <paramref name="occurredOnUtc"/> is the event's timestamp.</summary>
    public static CampaignActivityLog Create(
        Guid campaignId, string action, string description, DateTimeOffset occurredOnUtc)
    {
        Guard.Against.Default(campaignId);
        Guard.Against.NullOrWhiteSpace(action);
        Guard.Against.Null(description);

        return new CampaignActivityLog
        {
            Id = Guid.NewGuid(),
            CampaignId = campaignId,
            Action = action,
            Description = description.Length > MaxDescriptionLength ? description[..MaxDescriptionLength] : description,
            OccurredOnUtc = occurredOnUtc,
        };
    }
}
