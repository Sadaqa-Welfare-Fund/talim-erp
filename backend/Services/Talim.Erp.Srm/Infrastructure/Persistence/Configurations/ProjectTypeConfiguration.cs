using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Talim.Erp.Srm.Domain.Catalogues.ProjectTypes.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.Persistence.Configurations;

public sealed class ProjectTypeConfiguration : IEntityTypeConfiguration<ProjectType>
{
    public void Configure(EntityTypeBuilder<ProjectType> builder)
    {
        builder.ToTable("ProjectTypes");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Name).HasMaxLength(ProjectType.MaxNameLength).IsRequired();
        builder.Property(t => t.IsActive).IsRequired();

        // Case-insensitive name uniqueness, enforced by the database rather than only checked before writing:
        // a plain unique index on "Name" is case-sensitive in Postgres, so it would admit `MoU` beside `mou`
        // while the application treats the two as one name. DocumentTypeConfiguration carries the full
        // reasoning, including why a catalogue `Code` needs no equivalent; `catalogues` states the rule.
        builder.Property<string>("NormalizedName")
            .HasMaxLength(ProjectType.MaxNameLength)
            .HasComputedColumnSql("lower(\"Name\")", stored: true);

        builder.HasIndex("NormalizedName").IsUnique();

        builder.Ignore(t => t.DomainEvents);
    }
}
