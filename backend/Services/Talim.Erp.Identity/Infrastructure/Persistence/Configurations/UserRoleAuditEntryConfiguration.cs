using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Talim.Erp.Identity.Infrastructure.Persistence.Configurations;

public sealed class UserRoleAuditEntryConfiguration : IEntityTypeConfiguration<UserRoleAuditEntry>
{
    public void Configure(EntityTypeBuilder<UserRoleAuditEntry> builder)
    {
        builder.ToTable("authz_user_role_audit");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.RoleKey).IsRequired().HasMaxLength(200);
        builder.Property(e => e.Action).IsRequired().HasMaxLength(50);
        builder.Property(e => e.OccurredUtc).IsRequired();

        // Read path is "a user's history, newest first" — index the user, no hard FK (append-only audit that must
        // outlive the UserRole row it describes; the RoleKey snapshot keeps it readable).
        builder.HasIndex(e => e.UserId);
    }
}
