using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Aggregates;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Infrastructure.Persistence.Configurations;

public sealed class TaskItemConfiguration : IEntityTypeConfiguration<TaskItem>
{
    public void Configure(EntityTypeBuilder<TaskItem> builder)
    {
        builder.ToTable("Tasks");
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Title).HasMaxLength(TaskItem.MaxTitleLength).IsRequired();
        builder.Property(t => t.Description).HasMaxLength(TaskItem.MaxDescriptionLength);
        builder.Property(t => t.DueAt).IsRequired();

        // Stored by member name, not ordinal: a reordering of the SmartEnum must not silently reinterpret
        // existing rows. The ProjectConfiguration lines.
        builder.Property(t => t.Status)
            .HasConversion(s => s.Name, v => TaskItemStatus.FromName(v, ignoreCase: true))
            .HasMaxLength(30).IsRequired();
        builder.Property(t => t.Priority)
            .HasConversion(p => p.Name, v => TaskItemPriority.FromName(v, ignoreCase: true))
            .HasMaxLength(20).IsRequired();

        // AssigneeUserId is a bare local user id — required, but with NO foreign key: it names a user in the
        // Identity module, which this DbContext cannot reach. Existence is checked through IUserDirectory
        // before the write, the same way a project's manager is.
        builder.Property(t => t.AssigneeUserId).IsRequired();

        // Status-axis audit. CancelledByUserId is a bare local user id (no FK, cross-module), the timestamps
        // are nullable, and the reason shares TaskItem.MaxReasonLength with the block reason.
        builder.Property(t => t.CancellationReason).HasMaxLength(TaskItem.MaxReasonLength);

        // Block axis. Required flag with a false default so existing rows need no backfill; the three detail
        // columns are working state, cleared on unblock.
        builder.Property(t => t.IsBlocked).IsRequired();
        builder.Property(t => t.BlockReason).HasMaxLength(TaskItem.MaxReasonLength);
        // BlockedByUserId is a bare local user id (no FK, cross-module). BlockedOnUtc is a nullable timestamp.

        // Scalar reference-by-id FKs, restricted on delete so an owner cannot vanish out from under its tasks.
        // At most one of the four is set — the rule lives in the aggregate, not in a check constraint.
        builder.HasOne<TaskType>().WithMany().HasForeignKey(t => t.TaskTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<PartnerAggregate>().WithMany().HasForeignKey(t => t.PartnerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Campaign>().WithMany().HasForeignKey(t => t.CampaignId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Project>().WithMany().HasForeignKey(t => t.ProjectId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ContactAggregate>().WithMany().HasForeignKey(t => t.ContactId).OnDelete(DeleteBehavior.Restrict);

        // The source note — provenance, alongside the four owner FKs but not one of them. Restrict on delete
        // like the rest, and never exercised for a reason the other five do not share: a note is soft-deleted,
        // so retracting one leaves its row in place and this constraint has nothing to refuse.
        builder.HasOne<Note>().WithMany().HasForeignKey(t => t.SourceNoteId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(t => t.DueAt);
        builder.HasIndex(t => t.Status);
        builder.HasIndex(t => t.IsBlocked);
        builder.HasIndex(t => t.AssigneeUserId);
        builder.HasIndex(t => t.TaskTypeId);
        builder.HasIndex(t => t.PartnerId);
        builder.HasIndex(t => t.CampaignId);
        builder.HasIndex(t => t.ProjectId);
        builder.HasIndex(t => t.ContactId);

        // Indexed because a page of notes resolves its follow-ups by this column: one IN over up to a page's
        // worth of note ids, on every notes read that carries a note requiring one.
        builder.HasIndex(t => t.SourceNoteId);

        // Tag references → the shared tag-link mapping (TagLinkMapping): link rows in TaskTags, FK to Tags.
        builder.HasTags(t => t.Tags, "TaskItemId");

        builder.Ignore(t => t.DomainEvents);
    }
}

/// <summary>Join-table config for the task ↔ tag link entity, through the shared tag-link mapping: composite PK
/// (TaskItemId + TagId) and an FK to the Tags table. The composite key is what stops the same tag being attached
/// twice at the database, backing up the aggregate's de-duplication.</summary>
public sealed class TaskTagConfiguration : IEntityTypeConfiguration<TaskTag>
{
    public void Configure(EntityTypeBuilder<TaskTag> builder) => builder.IsTagLink("TaskTags", "TaskItemId");
}
