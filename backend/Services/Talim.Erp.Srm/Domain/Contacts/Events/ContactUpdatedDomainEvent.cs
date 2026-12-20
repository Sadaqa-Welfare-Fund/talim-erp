using Talim.Erp.SharedKernel.Events;

namespace Talim.Erp.Srm.Domain.Contacts.Events;

/// <summary>
/// A contact was edited through the full-replace update.
/// <para>
/// <strong>Names, no values.</strong> A contact is mostly channels — an e-mail address, a phone number, a
/// WhatsApp number, an emergency contact — so a record carrying values would be a second copy of the module's
/// most personal data, in a table read through a different screen. <see cref="ChangedFields"/> carries
/// identifiers alone.
/// </para>
/// <para>
/// An empty <see cref="ChangedFields"/> says detection could not see what moved (an owned value object, a
/// collection), not that nothing changed — see <c>UpdatedFields</c>.
/// </para>
/// </summary>
public sealed class ContactUpdatedDomainEvent : DomainEventBase
{
    public ContactUpdatedDomainEvent(
        Guid contactId, IReadOnlyList<string> changedFields, DateTimeOffset occurredOnUtc)
        : base(occurredOnUtc)
    {
        ContactId = contactId;
        ChangedFields = changedFields;
    }

    public Guid ContactId { get; }

    /// <summary>The property identifiers that changed. See the type remarks.</summary>
    public IReadOnlyList<string> ChangedFields { get; }
}
