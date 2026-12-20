using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Talim.Erp.Srm.Infrastructure.Persistence;

namespace Talim.Erp.Srm.Infrastructure.Persistence.Configurations;

public sealed class ProjectCodeSequenceConfiguration : IEntityTypeConfiguration<ProjectCodeSequence>
{
    public void Configure(EntityTypeBuilder<ProjectCodeSequence> builder)
    {
        builder.ToTable("ProjectCodeSequence");
        builder.HasKey(s => s.CampaignId);
        builder.Property(s => s.NextValue).IsRequired();
    }
}
