using Talim.Erp.SharedKernel.Events;
using Talim.Erp.Srm.Domain.Partners.Enums;

namespace Talim.Erp.Srm.Domain.Partners.Events;

/// <summary>
/// The partner's risk level moved from one band to another.
/// <para>
/// Raised only on a real band change. A score moving from 4.10 to 4.30 raises nothing, because Low is still
/// Low, and a log line for it would be noise.
/// </para>
/// <para>
/// <see cref="Score"/> travels with the event so the log entry can name the number that caused the move. Absent
/// when the last rating was retracted and the partner returned to Unassessed.
/// </para>
/// </summary>
public sealed class PartnerRiskLevelChangedDomainEvent : DomainEventBase
{
    public PartnerRiskLevelChangedDomainEvent(
        Guid partnerId,
        RiskLevel previous,
        RiskLevel current,
        decimal? score,
        DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        PartnerId = partnerId;
        Previous = previous;
        Current = current;
        Score = score;
    }

    public Guid PartnerId { get; }

    public RiskLevel Previous { get; }

    public RiskLevel Current { get; }

    /// <summary>The score that produced <see cref="Current"/>, or null when the partner has no live ratings.</summary>
    public decimal? Score { get; }
}
