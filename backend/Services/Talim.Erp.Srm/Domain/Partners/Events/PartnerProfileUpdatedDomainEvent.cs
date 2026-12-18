using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Partners.Events;

/// <summary>
/// A partner's profile was edited through the full-replace update.
/// <para>
/// <strong>Names, no values.</strong> <see cref="ChangedFields"/> carries the identifiers of the fields that
/// moved and nothing about what they moved from or to. A partner's profile holds bank account numbers, IBANs,
/// an e-mail address, a phone number and an address; a record that carries no values cannot disclose one, which
/// is a stronger guarantee than any list of fields to redact.
/// </para>
/// <para>
/// An empty <see cref="ChangedFields"/> is meaningful rather than degenerate: it says the edit happened and
/// detection could not see what moved — an owned value object or a collection. It never means "nothing
/// changed", because an edit with nothing to report raises no event at all. <c>UpdatedFields</c> owns that
/// distinction.
/// </para>
/// </summary>
public sealed class PartnerProfileUpdatedDomainEvent : DomainEventBase
{
    public PartnerProfileUpdatedDomainEvent(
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
