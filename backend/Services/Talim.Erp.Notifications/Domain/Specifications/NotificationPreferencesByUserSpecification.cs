using Ardalis.Specification;
using Talim.Erp.Notifications.Domain.Aggregates;

namespace Talim.Erp.Notifications.Domain.Specifications;

/// <summary>
/// Every preference row a user has stored, across all channels. Criteria only — its caller reads the set into
/// a map rather than displaying it, so ordering and paging would describe nothing.
///
/// <para>
/// One specification for every channel rather than one lookup per channel. The preferences screen wants the
/// whole set, the unique <c>(UserId, Channel)</c> index serves the <c>UserId</c> prefix, and the row count is
/// bounded by <c>NotificationChannel.List</c> — so the set costs one round trip, where asking channel by
/// channel cost one each, awaited in turn.
/// </para>
///
/// <para>
/// Not a replacement for <c>GetByUserAndChannelAsync</c>: the upsert command and the dispatcher each address
/// one known channel, and a single row is what they should read.
/// </para>
/// </summary>
public sealed class NotificationPreferencesByUserSpecification : Specification<NotificationPreference>
{
    /// <param name="userId">Local user UUID (User.Id) — never the Keycloak external ID.</param>
    public NotificationPreferencesByUserSpecification(Guid userId) =>
        Query.Where(preference => preference.UserId == userId);
}
