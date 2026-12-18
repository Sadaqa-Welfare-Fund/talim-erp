using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Partners.Events;

/// <summary>
/// A partner's compliance data was edited through the full-replace update.
/// <para>
/// Distinct from <see cref="PartnerProfileUpdatedDomainEvent"/> because the two are distinct acts, reached
/// through distinct commands with distinct permissions: compliance is assessment — risk level, red flags,
/// due diligence, programme-area judgements — where the profile is identity. Collapsing them into one
/// <c>Updated</c> action would make the trail unable to answer "who last touched this partner's compliance",
/// which is the question the trail exists for.
/// </para>
/// <para>
/// Carries field names and no values, and an empty list means detection saw nothing rather than nothing having
/// changed — see <see cref="PartnerProfileUpdatedDomainEvent"/> and <c>UpdatedFields</c>.
/// </para>
/// </summary>
public sealed class PartnerComplianceUpdatedDomainEvent : DomainEventBase
{
    public PartnerComplianceUpdatedDomainEvent(
        Guid partnerId, IReadOnlyList<string> changedFields, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        PartnerId = partnerId;
        ChangedFields = changedFields;
    }

    public Guid PartnerId { get; }

    /// <summary>The property identifiers that changed. See the type remarks.</summary>
    public IReadOnlyList<string> ChangedFields { get; }
}
