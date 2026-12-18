using Talim.Erp.Identity.Domain.Aggregates.User;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Talim.Erp.Identity.Infrastructure.Persistence.Configurations;

public sealed class UserLifecycleAuditEntryConfiguration : IEntityTypeConfiguration<UserLifecycleAuditEntry>
{
    public void Configure(EntityTypeBuilder<UserLifecycleAuditEntry> builder)
    {
        builder.ToTable("UserLifecycleAuditEntries");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Action).IsRequired().HasMaxLength(50);
        builder.Property(e => e.OccurredUtc).IsRequired();

        // Read path is "a user's history, newest first" — index the user, no hard FK (append-only audit that must
        // outlive the state of the user row it describes).
        builder.HasIndex(e => e.UserId);
    }
}
