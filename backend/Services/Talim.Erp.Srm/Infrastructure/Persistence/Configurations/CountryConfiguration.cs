using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Talim.Erp.Srm.Domain.Catalogues.Countries;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.Persistence.Configurations;

public sealed class CountryConfiguration : IEntityTypeConfiguration<Country>
{
    public void Configure(EntityTypeBuilder<Country> builder)
    {
        builder.ToTable("Countries");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Name).HasMaxLength(Country.MaxNameLength).IsRequired();
        builder.Property(c => c.Code).HasMaxLength(3).IsRequired();
        builder.Property(c => c.IsActive).IsRequired();

        // Name is the natural key. DB-level uniqueness is a backstop; case-insensitive uniqueness is
        // enforced in the handler (every write goes through it).
        // Case-insensitive name uniqueness, enforced by the database rather than only checked before writing:
        // a plain unique index on "Name" is case-sensitive in Postgres, so it would admit `MoU` beside `mou`
        // while the application treats the two as one name. DocumentTypeConfiguration carries the full
        // reasoning, including why a catalogue `Code` needs no equivalent; `catalogues` states the rule.
        builder.Property<string>("NormalizedName")
            .HasMaxLength(Country.MaxNameLength)
            .HasComputedColumnSql("lower(\"Name\")", stored: true);

        builder.HasIndex("NormalizedName").IsUnique();
        // Deliberately a plain unique index, unlike the name above: Country.Create/Update canonicalises the code
        // with Trim().ToUpperInvariant() before it is stored, so two codes differing only in case cannot reach
        // the database as different values. The canonical form makes the invariant unrepresentable rather than
        // merely checked, which is exactly what a display name cannot do.
        builder.HasIndex(c => c.Code).IsUnique();

        builder.Ignore(c => c.DomainEvents);
    }
}
