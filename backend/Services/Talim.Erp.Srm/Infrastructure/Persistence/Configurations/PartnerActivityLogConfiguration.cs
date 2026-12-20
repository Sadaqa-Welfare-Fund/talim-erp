using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Talim.Erp.Srm.Domain.Partners.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.Persistence.Configurations;

public sealed class PartnerActivityLogConfiguration : IEntityTypeConfiguration<PartnerActivityLog>
{
    public void Configure(EntityTypeBuilder<PartnerActivityLog> builder)
    {
        builder.ToTable("PartnerActivityLogs");
        builder.HasKey(log => log.Id);

        builder.Property(log => log.PartnerId).IsRequired();
        builder.Property(log => log.Action).HasMaxLength(64).IsRequired();
        builder.Property(log => log.Description).HasMaxLength(PartnerActivityLog.MaxDescriptionLength).IsRequired();
        builder.Property(log => log.OccurredOnUtc).IsRequired();

        builder.Ignore(log => log.DomainEvents);

        // Referenced by partner id only — no FK, no navigation. The log is a separate aggregate that records the
        // partner's history; it never walks into the Partner, and an enforced constraint is not needed for an
        // append-only audit trail (mirrors sadaqa's AssetActivityLog). The composite index serves the read:
        // the per-partner timeline ordered by time.
        builder.HasIndex(log => new { log.PartnerId, log.OccurredOnUtc });

        // The cross-parent read: newest-first over the WHOLE log, which the composite index above cannot serve
        // — it leads with the parent id, and an ordering with no parent to filter by cannot use it. Declared
        // descending on both columns so the ordering, tiebreak included, comes straight off the index instead of
        // a sort on top of it. Both indexes stay: the composite serves the per-parent timeline every activity
        // tab reads, and trading a hot narrow read for a cold broad one would be the wrong swap.
        builder.HasIndex(log => new { log.OccurredOnUtc, log.Id }).IsDescending(true, true);
    }
}
