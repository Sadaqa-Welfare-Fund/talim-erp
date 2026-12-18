using Ardalis.GuardClauses;
using Talim.Erp.SharedKernel.Common;
using Talim.Erp.Srm.Domain.Common;

namespace Talim.Erp.Srm.Domain.Contacts.Aggregates;

/// <summary>
/// An append-only entry in a contact's activity log — one row per logged Contact domain event. Written by the
/// event handlers, never mutated. The actor and write time come from the central audit columns (<c>CreatedBy</c>,
/// <c>CreatedOnUtc</c>); <see cref="OccurredOnUtc"/> is the moment the logged event occurred, carried from the
/// event so the domain reads no clock. Contact keeps its <c>IsActive</c> two-axis shape — it gains a log, not a
/// status machine.
/// </summary>
public sealed class ContactActivityLog : AuditableEntity, IAggregateRoot, IActivityLogEntry
{
    /// <summary>Bounds the <see cref="Description"/> column; the factory truncates to it. Slice-local.</summary>
    public const int MaxDescriptionLength = 500;

    private ContactActivityLog()
    {
    }

    public Guid ContactId { get; private set; }
    public string Action { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public DateTimeOffset OccurredOnUtc { get; private set; }

    public static ContactActivityLog Create(
        Guid contactId, string action, string description, DateTimeOffset occurredOnUtc)
    {
        Guard.Against.Default(contactId);
        Guard.Against.NullOrWhiteSpace(action);
        Guard.Against.Null(description);

        return new ContactActivityLog
        {
            Id = Guid.NewGuid(),
            ContactId = contactId,
            Action = action,
            Description = description.Length > MaxDescriptionLength ? description[..MaxDescriptionLength] : description,
            OccurredOnUtc = occurredOnUtc,
        };
    }
}
