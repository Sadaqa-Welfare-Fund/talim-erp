using Talim.Erp.Notifications.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Talim.Erp.Notifications.Infrastructure.Persistence.Configurations;

public sealed class NotificationTemplateConfiguration : IEntityTypeConfiguration<NotificationTemplate>
{
    public void Configure(EntityTypeBuilder<NotificationTemplate> builder)
    {
        builder.ToTable("NotificationTemplates");

        builder.HasKey(template => template.Id);

        builder.Property(template => template.Key)
            .HasMaxLength(150)
            .IsRequired();

        builder.HasIndex(template => template.Key)
            .IsUnique();

        builder.Property(template => template.SubjectTemplate)
            .IsRequired();

        builder.Property(template => template.BodyTemplate)
            .IsRequired();

        builder.Ignore(template => template.DomainEvents);
    }
}


