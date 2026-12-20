using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Talim.Erp.Srm.Domain.Contacts.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.Persistence.Configurations;

public sealed class ContactActivityLogConfiguration : IEntityTypeConfiguration<ContactActivityLog>
{
    public void Configure(EntityTypeBuilder<ContactActivityLog> builder)
    {
        builder.ToTable("ContactActivityLogs");
        builder.HasKey(log => log.Id);

        builder.Property(log => log.ContactId).IsRequired();
        builder.Property(log => log.Action).HasMaxLength(64).IsRequired();
        builder.Property(log => log.Description).HasMaxLength(ContactActivityLog.MaxDescriptionLength).IsRequired();
        builder.Property(log => log.OccurredOnUtc).IsRequired();

        builder.Ignore(log => log.DomainEvents);

        // Referenced by contact id only — no FK, no navigation (append-only audit trail, mirrors the other logs).
        // The composite index serves the read: the per-contact timeline ordered by time.
        builder.HasIndex(log => new { log.ContactId, log.OccurredOnUtc });

        // The cross-parent read: newest-first over the WHOLE log, which the composite index above cannot serve
        // — it leads with the parent id, and an ordering with no parent to filter by cannot use it. Declared
        // descending on both columns so the ordering, tiebreak included, comes straight off the index instead of
        // a sort on top of it. Both indexes stay: the composite serves the per-parent timeline every activity
        // tab reads, and trading a hot narrow read for a cold broad one would be the wrong swap.
        builder.HasIndex(log => new { log.OccurredOnUtc, log.Id }).IsDescending(true, true);
    }
}
