using Talim.Erp.Identity.Domain.Aggregates.Authorization;
using Talim.Erp.Identity.Domain.Aggregates.User;
using Talim.Erp.Identity.Infrastructure.Entities;
using Talim.Erp.SharedKernel.Persistence;
using Microsoft.EntityFrameworkCore;
using Wolverine.EntityFrameworkCore;

namespace Talim.Erp.Identity.Infrastructure.Persistence;

public sealed class IdentityDbContext : DbContext, IModuleDbContext
{
    public IdentityDbContext(DbContextOptions<IdentityDbContext> options)
        : base(options)
    {
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.ApplyUtcDateTimeOffsetConversions();
    }

    DbContext IModuleDbContext.Instance => this;

    public DbSet<User> Users => Set<User>();

    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<UserRoleAuditEntry> UserRoleAuditEntries => Set<UserRoleAuditEntry>();
    public DbSet<UserLifecycleAuditEntry> UserLifecycleAuditEntries => Set<UserLifecycleAuditEntry>();
    public DbSet<AuthzMapVersion> AuthzMapVersions => Set<AuthzMapVersion>();

    public DbSet<IdentitySyncHistory> IdentitySyncHistories => Set<IdentitySyncHistory>();

    public DbSet<IdentitySyncIssue> IdentitySyncIssues => Set<IdentitySyncIssue>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(IdentityDbContext).Assembly);
        modelBuilder.ApplySoftDeleteFilters();

        // Co-locate the Wolverine durable outbox tables in this module's own database so integration
        // events commit in the SAME transaction as the business data (a true transactional outbox).
        // Guarded to Npgsql: the envelope storage uses Postgres-specific types, and the SQLite-based
        // integration tests must not try to create these tables.
        if (Database.IsNpgsql())
        {
            modelBuilder.MapWolverineEnvelopeStorage("wolverine");
        }
    }
}
