using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Talim.Erp.Srm.Domain.Catalogues.Currencies.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.Persistence.Configurations;

public sealed class CurrencyConfiguration : IEntityTypeConfiguration<Currency>
{
    public void Configure(EntityTypeBuilder<Currency> builder)
    {
        builder.ToTable("Currencies");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Code).HasMaxLength(3).IsRequired();
        builder.Property(c => c.Name).HasMaxLength(Currency.MaxNameLength).IsRequired();
        builder.Property(c => c.IsActive).IsRequired();

        // Deliberately a plain unique index, Currency.Create/Update canonicalises the code
        // with Trim().ToUpperInvariant() before it is stored, so two codes differing only in case cannot reach
        // the database as different values. The canonical form makes the invariant unrepresentable rather than
        // merely checked, which is exactly what a display name cannot do.
        builder.HasIndex(c => c.Code).IsUnique();

        builder.Ignore(c => c.DomainEvents);
    }
}
