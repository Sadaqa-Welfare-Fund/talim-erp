using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.Persistence.Configurations;

public sealed class CityConfiguration : IEntityTypeConfiguration<City>
{
    public void Configure(EntityTypeBuilder<City> builder)
    {
        builder.ToTable("Cities");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.CountryId).IsRequired();
        builder.Property(c => c.Name).HasMaxLength(City.MaxNameLength).IsRequired();
        builder.Property(c => c.IsActive).IsRequired();

        // Reference-by-id: the city holds the FK and the aggregate never navigates into Country, so the
        // principal is named here rather than through a navigation property. Restrict rather than cascade —
        // retiring a country is the supported way to take it out of use, and silently deleting its cities
        // would strand every address and project referencing them.
        builder.HasOne<Country>()
            .WithMany()
            .HasForeignKey(c => c.CountryId)
            .OnDelete(DeleteBehavior.Restrict);

        // Composite, not on Name alone as in the flat catalogues: a city belongs to one country and
        // "Springfield" has to be creatable under two countries as two independent rows.
        //
        // Case-insensitive within that scope, and only within it. The lowercased name is a computed column so
        // the database rejects `Zinder` beside `zinder` under the same country — the rule the application
        // already applies — while leaving them free under different ones. AssessmentCriterionConfiguration
        // carries the same shape; DocumentTypeConfiguration carries the reasoning for the mechanism, and
        // `catalogues` states the rule.
        builder.Property<string>("NormalizedName")
            .HasMaxLength(City.MaxNameLength)
            .HasComputedColumnSql("lower(\"Name\")", stored: true);

        builder.HasIndex("CountryId", "NormalizedName").IsUnique();

        builder.Ignore(c => c.DomainEvents);
    }
}
