using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Currencies.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.ProjectTypes.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Enums;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.Persistence.Configurations;

public sealed class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> builder)
    {
        builder.ToTable("Projects");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Title).HasMaxLength(300).IsRequired();
        builder.HasOne<City>().WithMany().HasForeignKey(p => p.CityId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => p.CityId);
        builder.Property(p => p.Description).HasMaxLength(2000);
        builder.Property(p => p.Code).HasMaxLength(40).IsRequired();
        builder.Property(p => p.Year).IsRequired();
        builder.Property(p => p.SequenceInCampaign).IsRequired();
        builder.HasIndex(p => p.Code).IsUnique();

        builder.Property(p => p.Status)
            .HasConversion(s => s.Name, v => ProjectStatus.FromName(v, ignoreCase: true))
            .HasMaxLength(30).IsRequired();
        builder.Property(p => p.Priority)
            .HasConversion(pr => pr.Name, v => ProjectPriority.FromName(v, ignoreCase: true))
            .HasMaxLength(20).IsRequired();

        builder.Property(p => p.IsPaused).IsRequired();
        builder.Property(p => p.PauseReason).HasMaxLength(Project.MaxReasonLength);
        // PausedByUserId is a bare local user id (no FK, cross-module). PausedOnUtc is a nullable timestamp.
        builder.Property(p => p.ExchangeRateToBase).HasColumnType("decimal(18,10)").IsRequired();
        builder.Property(p => p.TargetQty);
        builder.Property(p => p.BeneficiaryCount);

        // Transition audit — who/when/why.
        builder.Property(p => p.RejectionReason).HasMaxLength(Project.MaxReasonLength);
        builder.Property(p => p.CancellationReason).HasMaxLength(Project.MaxReasonLength);

        // Scalar reference-by-id FKs, restricted on delete. ManagerUserId has NO FK (cross-module local Guid).
        builder.HasOne<ProjectType>().WithMany().HasForeignKey(p => p.ProjectTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Campaign>().WithMany().HasForeignKey(p => p.CampaignId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PartnerAggregate>().WithMany().HasForeignKey(p => p.PartnerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Country>().WithMany().HasForeignKey(p => p.CountryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Currency>().WithMany().HasForeignKey(p => p.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => p.CampaignId);
        builder.HasIndex(p => p.PartnerId);
        builder.HasIndex(p => p.CountryId);
        builder.HasIndex(p => p.ProjectTypeId);
        builder.HasIndex(p => p.Status);

        // Period as two indexed UTC date columns (the Partner.Address / CampaignPeriod OwnsOne pattern).
        builder.OwnsOne(p => p.Period, period =>
        {
            period.Property(x => x.StartDate).HasColumnName("StartDate").IsRequired();
            // EndDate is nullable — an ongoing project has no end.
            period.Property(x => x.EndDate).HasColumnName("EndDate");
            period.HasIndex(x => x.StartDate);
        });
        builder.Navigation(p => p.Period).IsRequired();

        // Tag references → the shared tag-link mapping (TagLinkMapping): link rows in ProjectTags, FK to Tags.
        builder.HasTags(p => p.Tags, "ProjectId");

        builder.Ignore(p => p.DomainEvents);
    }
}

/// <summary>Join-table config for the project ↔ tag link, through the shared tag-link mapping: composite PK
/// (ProjectId + TagId) and an FK to the Tags table.</summary>
public sealed class ProjectTagConfiguration : IEntityTypeConfiguration<ProjectTag>
{
    public void Configure(EntityTypeBuilder<ProjectTag> builder) => builder.IsTagLink("ProjectTags", "ProjectId");
}
