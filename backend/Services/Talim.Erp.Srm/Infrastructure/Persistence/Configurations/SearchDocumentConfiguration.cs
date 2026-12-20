using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Talim.Erp.Srm.Infrastructure.Persistence.Configurations;

public sealed class SearchDocumentConfiguration : IEntityTypeConfiguration<SearchDocument>
{
    public void Configure(EntityTypeBuilder<SearchDocument> builder)
    {
        builder.ToTable("SearchDocuments");
        builder.HasKey(d => new { d.EntityType, d.EntityId });

        builder.Property(d => d.CountryIds).HasColumnType("uuid[]");
        builder.Property(d => d.TagIds).HasColumnType("uuid[]");

        // stored: true is mandatory — PG18 defaults to VIRTUAL, which forbids user functions.
        builder.Property(d => d.TitleNorm)
            .HasComputedColumnSql("public.srm_search_normalize(\"Title\")", stored: true)
            .ValueGeneratedOnAddOrUpdate();
        builder.Property(d => d.TextNorm)
            .HasComputedColumnSql(
                "public.srm_search_normalize(coalesce(\"Code\" || ' ', '') || \"Title\" || coalesce(' ' || \"Body\", ''))",
                stored: true)
            .ValueGeneratedOnAddOrUpdate();

        builder.HasIndex(d => d.TextNorm).HasMethod("gin").HasOperators("gin_trgm_ops");
        builder.HasIndex(d => d.TagIds).HasMethod("gin");
        builder.HasIndex(d => d.CountryIds).HasMethod("gin");

        builder.HasIndex(d => new { d.EntityType, d.UpdatedOnUtc, d.EntityId })
            .IsDescending(false, true, false);
        builder.HasIndex(d => new { d.UpdatedOnUtc, d.EntityType, d.EntityId })
            .IsDescending(true, false, false);
        builder.HasIndex(d => d.ResponsibleUserId);
        builder.HasIndex(d => d.PartnerId);
        builder.HasIndex(d => d.CampaignId);
        builder.HasIndex(d => d.ProjectId);
        builder.HasIndex(d => d.ContactId);
        builder.HasIndex(d => d.TaskId);
    }
}
