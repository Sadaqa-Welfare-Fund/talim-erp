using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Campaigns.Enums;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.Persistence.Configurations;

public sealed class CampaignConfiguration : IEntityTypeConfiguration<Campaign>
{
    public void Configure(EntityTypeBuilder<Campaign> builder)
    {
        builder.ToTable("Campaigns");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Name).HasMaxLength(300).IsRequired();
        builder.Property(c => c.Description).HasMaxLength(2000);

        // SmartEnum persists by name, never by ordinal: a reordered enum must not reinterpret stored rows.
        builder.Property(c => c.Status)
            .HasConversion(s => s.Name, v => CampaignStatus.FromName(v, ignoreCase: true))
            .HasMaxLength(30).IsRequired();

        // CampaignType is a required reference-by-id to the CampaignTypes catalogue (FK, no navigation). A
        // scalar rather than a link table: a campaign has exactly one type, which is PartnerTypeId's shape.
        builder.Property(c => c.CampaignTypeId).IsRequired();
        builder.HasOne<CampaignType>().WithMany().HasForeignKey(c => c.CampaignTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(c => c.CampaignTypeId);

        // The period is an owned value object mapped to two scalar columns — not jsonb, so the list can filter
        // by date with an index seek. HasColumnName keeps them StartDate/EndDate rather than the convention's
        // Period_StartDate. Same OwnsOne pattern as Partner.Address; UtcDateTimeOffsetConvention applies to
        // owned types too, so no per-property UTC handling is needed.
        builder.OwnsOne(c => c.Period, period =>
        {
            period.Property(p => p.StartDate).HasColumnName("StartDate").IsRequired();
            period.Property(p => p.EndDate).HasColumnName("EndDate").IsRequired();
            period.HasIndex(p => p.StartDate);
        });
        builder.Navigation(c => c.Period).IsRequired();

        // The manager is a bare optional Guid: no foreign key and no constraint. The Identity module is not
        // built yet, so there is no user table to reference; this stays intentionally unconstrained until it is.
        builder.Property(c => c.ManagerUserId);

        // Tag references → the shared tag-link mapping (TagLinkMapping): link rows in CampaignTags, FK to Tags.
        builder.HasTags(c => c.Tags, "CampaignId");

        builder.Ignore(c => c.DomainEvents);

        builder.HasIndex(c => c.Name);
        builder.HasIndex(c => c.Status);
    }
}

/// <summary>Join-table config for the campaign ↔ tag link, through the shared tag-link mapping: composite PK
/// (CampaignId + TagId) and an FK to the Tags table.</summary>
public sealed class CampaignTagConfiguration : IEntityTypeConfiguration<CampaignTag>
{
    public void Configure(EntityTypeBuilder<CampaignTag> builder) => builder.IsTagLink("CampaignTags", "CampaignId");
}
