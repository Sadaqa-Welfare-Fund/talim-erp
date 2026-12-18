using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.Persistence.Configurations;

public sealed class AssessmentCriterionConfiguration : IEntityTypeConfiguration<AssessmentCriterion>
{
    public void Configure(EntityTypeBuilder<AssessmentCriterion> builder)
    {
        builder.ToTable("AssessmentCriteria");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.PartnerTypeId).IsRequired();
        builder.Property(c => c.Name).HasMaxLength(AssessmentCriterion.MaxNameLength).IsRequired();
        builder.Property(c => c.IsActive).IsRequired();

        // Reference-by-id: the criterion holds the FK and the aggregate never navigates into PartnerType, so
        // the principal is named here rather than through a navigation property. Restrict rather than cascade
        // — retiring a partner type is the supported way to take it out of use, and silently deleting its
        // criteria would take the ratings recorded against them with it.
        builder.HasOne<PartnerType>()
            .WithMany()
            .HasForeignKey(c => c.PartnerTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        // Composite, not on Name alone as in the other catalogues: a criterion belongs to one partner type and
        // "Communication" has to be creatable under NGO and under Government Agency as two independent rows.
        //
        // Case-insensitive within that scope, and only within it. The lowercased name is a computed column so
        // the database rejects `Communication` beside `communication` under the same partner type — the rule
        // the application already applies — while leaving them free under different ones. Widening the scope
        // here would be a different change: DocumentTypeConfiguration carries the reasoning for the mechanism,
        // and `catalogues` states the rule.
        builder.Property<string>("NormalizedName")
            .HasMaxLength(AssessmentCriterion.MaxNameLength)
            .HasComputedColumnSql("lower(\"Name\")", stored: true);

        builder.HasIndex("PartnerTypeId", "NormalizedName").IsUnique();

        builder.Ignore(c => c.DomainEvents);
    }
}
