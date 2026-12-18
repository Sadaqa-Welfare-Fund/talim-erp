namespace Talim.Erp.Srm.Domain.Common;

/// <summary>
/// The columns every SRM activity log shares — the ones a cross-parent read filters, orders and projects by.
/// <para>
/// Read-only, and deliberately so: this is what lets <see cref="ActivityFeedFilter"/> state the filtering rules
/// once instead of five times, and <c>InteractionMappers.ToRow</c> state the projection once instead of five
/// times, without giving anything a way to write a log row through it.
/// </para>
/// <para>
/// The parent id stays off it, and that is the one deliberate gap. It is the single column the five do not share
/// (<c>PartnerId</c>, <c>ContactId</c>, …), so a cross-parent read passes it in explicitly rather than reading it
/// through here. Naming it on the interface would make the five call sites look identical when the thing they
/// differ by is exactly that column.
/// </para>
/// <para>
/// Implemented by the five log aggregates and mapped by nothing: EF ignores interfaces, exactly as it does for
/// <c>IAuditable</c>, which the same rows already implement for the same kind of reason.
/// </para>
/// </summary>
public interface IActivityLogEntry
{
    /// <summary>The row's own identity, which the feed's ordering uses as its tiebreak.</summary>
    Guid Id { get; }

    /// <summary>The short code naming what happened, e.g. <c>Activated</c>, <c>ProfileUpdated</c>.</summary>
    string Action { get; }

    /// <summary>The text recorded when the event happened, carried unaltered and never recomposed on read.</summary>
    string Description { get; }

    /// <summary>When the logged event occurred — the event's own timestamp, not the write time.</summary>
    DateTimeOffset OccurredOnUtc { get; }

    /// <summary>The audit stamp: the acting user's canonical local UUID, or nothing. Stamped centrally by
    /// <c>AuditableEntityInterceptor</c>; never written by domain code.</summary>
    string? CreatedBy { get; }
}
