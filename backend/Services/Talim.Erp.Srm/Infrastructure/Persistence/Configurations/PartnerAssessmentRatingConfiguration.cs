using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Aggregates;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Infrastructure.Persistence.Configurations;

public sealed class PartnerAssessmentRatingConfiguration : IEntityTypeConfiguration<PartnerAssessmentRating>
{
    public void Configure(EntityTypeBuilder<PartnerAssessmentRating> builder)
    {
        builder.ToTable("PartnerAssessmentRatings");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Score).IsRequired();
        builder.Property(r => r.Comment).HasMaxLength(PartnerAssessmentRating.MaxCommentLength);

        // RatedByUserId is a bare local user id — required, but with NO foreign key: it names a user in the
        // Identity module, which this DbContext cannot reach. Existence and activeness are checked through
        // IUserDirectory before the write, the same way a note's author is.
        builder.Property(r => r.RatedByUserId).IsRequired();

        // Reference-by-id on both sides: the rating holds the FKs and navigates into neither aggregate.
        // Restrict rather than cascade — neither a partner nor a criterion is deletable through the API, and
        // deleting one out from under recorded judgements would destroy history rather than retire it.
        builder.HasOne<PartnerAggregate>()
            .WithMany()
            .HasForeignKey(r => r.PartnerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<AssessmentCriterion>()
            .WithMany()
            .HasForeignKey(r => r.AssessmentCriterionId)
            .OnDelete(DeleteBehavior.Restrict);

        // Deliberately NOT unique. Rating the same criterion again is the feature — repeated ratings over time
        // are what a per-criterion average is computed from. The index serves the two reads that matter: one
        // partner's rating list, and the future GROUP BY AssessmentCriterionId behind that average.
        builder.HasIndex(r => new { r.PartnerId, r.AssessmentCriterionId });

        // The list orders by CreatedOnUtc descending and pages over that order, so the column earns an index —
        // the same reason NoteConfiguration gives for indexing its own.
        builder.HasIndex(r => r.CreatedOnUtc);

        builder.Ignore(r => r.DomainEvents);
    }
}
