using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.Persistence.Configurations;

public sealed class ProgramAreaConfiguration : IEntityTypeConfiguration<ProgramArea>
{
    public void Configure(EntityTypeBuilder<ProgramArea> builder)
    {
        builder.ToTable("ProgramAreas");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Name).HasMaxLength(ProgramArea.MaxNameLength).IsRequired();
        builder.Property(p => p.Description).HasMaxLength(ProgramArea.MaxDescriptionLength);
        builder.Property(p => p.IsActive).IsRequired();

        // Case-insensitive name uniqueness, enforced by the database rather than only checked before writing:
        // a plain unique index on "Name" is case-sensitive in Postgres, so it would admit `MoU` beside `mou`
        // while the application treats the two as one name. DocumentTypeConfiguration carries the full
        // reasoning, including why a catalogue `Code` needs no equivalent; `catalogues` states the rule.
        builder.Property<string>("NormalizedName")
            .HasMaxLength(ProgramArea.MaxNameLength)
            .HasComputedColumnSql("lower(\"Name\")", stored: true);

        builder.HasIndex("NormalizedName").IsUnique();

        builder.Ignore(p => p.DomainEvents);
    }
}
