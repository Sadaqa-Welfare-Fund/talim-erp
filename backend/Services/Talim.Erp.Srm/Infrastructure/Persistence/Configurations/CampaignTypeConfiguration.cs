using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.Persistence.Configurations;

public sealed class CampaignTypeConfiguration : IEntityTypeConfiguration<CampaignType>
{
    public void Configure(EntityTypeBuilder<CampaignType> builder)
    {
        builder.ToTable("CampaignTypes");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Name).HasMaxLength(CampaignType.MaxNameLength).IsRequired();
        builder.Property(t => t.Code).HasMaxLength(3).IsRequired();
        builder.Property(t => t.IsActive).IsRequired();

        // Case-insensitive name uniqueness, enforced by the database rather than only checked before writing:
        // a plain unique index on "Name" is case-sensitive in Postgres, so it would admit `MoU` beside `mou`
        // while the application treats the two as one name. DocumentTypeConfiguration carries the full
        // reasoning, including why a catalogue `Code` needs no equivalent; `catalogues` states the rule.
        builder.Property<string>("NormalizedName")
            .HasMaxLength(CampaignType.MaxNameLength)
            .HasComputedColumnSql("lower(\"Name\")", stored: true);

        builder.HasIndex("NormalizedName").IsUnique();
        // Deliberately a plain unique index, unlike the name above: CampaignType.Create/Update canonicalises the code
        // with Trim().ToUpperInvariant() before it is stored, so two codes differing only in case cannot reach
        // the database as different values. The canonical form makes the invariant unrepresentable rather than
        // merely checked, which is exactly what a display name cannot do.
        builder.HasIndex(t => t.Code).IsUnique();

        builder.Ignore(t => t.DomainEvents);
    }
}
