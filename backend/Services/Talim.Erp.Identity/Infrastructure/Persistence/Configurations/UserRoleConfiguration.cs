using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Talim.Erp.Identity.Infrastructure.Persistence.Configurations;

public sealed class UserRoleConfiguration : IEntityTypeConfiguration<UserRole>
{
    public void Configure(EntityTypeBuilder<UserRole> builder)
    {
        builder.ToTable("authz_user_roles");
        builder.HasKey(ur => ur.Id);

        // FK on RoleId only: roles live in this same context. UserId references the local user identity but
        // gets no hard FK — assignment is kept decoupled from the directory-mirror row lifecycle (ADR-0009 /
        // design.md); the handler validates the user exists. An index keeps per-user lookups fast.
        builder.HasOne<Role>().WithMany().HasForeignKey(ur => ur.RoleId).OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(ur => new { ur.UserId, ur.RoleId }).IsUnique();
        builder.HasIndex(ur => ur.UserId);
    }
}
