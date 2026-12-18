using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Documents.Aggregates;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Infrastructure.Persistence.Configurations;

public sealed class NoteConfiguration : IEntityTypeConfiguration<Note>
{
    public void Configure(EntityTypeBuilder<Note> builder)
    {
        builder.ToTable("Notes");
        builder.HasKey(n => n.Id);

        builder.Property(n => n.Body).HasMaxLength(Note.MaxBodyLength).IsRequired();

        // AuthorUserId is a bare local user id — required, but with NO foreign key: it names a user in the
        // Identity module, which this DbContext cannot reach. Existence is checked through IUserDirectory
        // before the write, the same way a task's assignee is.
        builder.Property(n => n.AuthorUserId).IsRequired();

        // Two facts about the observation, both non-null with a false default so every row written before they
        // existed reads as what it was. Neither is indexed: no read narrows on either — the API returns them
        // and filters on neither — and an index on a boolean whose distribution is heavily one-sided earns
        // nothing anyway. Add one with the read that needs it, not before.
        builder.Property(n => n.IsIncident).IsRequired().HasDefaultValue(false);
        builder.Property(n => n.FollowUpRequired).IsRequired().HasDefaultValue(false);

        // Scalar reference-by-id FKs, restricted on delete so an owner cannot vanish out from under its notes.
        // At most one of the five is set — the rule lives in the aggregate, not in a check constraint.
        builder.HasOne<PartnerAggregate>().WithMany().HasForeignKey(n => n.PartnerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Campaign>().WithMany().HasForeignKey(n => n.CampaignId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Project>().WithMany().HasForeignKey(n => n.ProjectId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ContactAggregate>().WithMany().HasForeignKey(n => n.ContactId).OnDelete(DeleteBehavior.Restrict);
        // Restrict applies to the task on the same terms, though nothing exercises it today: the task endpoints
        // offer create, update, get, list, status and block, and no delete. The constraint is here for when one
        // is added, not as a response to one that exists.
        builder.HasOne<TaskItem>().WithMany().HasForeignKey(n => n.TaskId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(n => n.AuthorUserId);
        builder.HasIndex(n => n.PartnerId);
        builder.HasIndex(n => n.CampaignId);
        builder.HasIndex(n => n.ProjectId);
        builder.HasIndex(n => n.ContactId);
        builder.HasIndex(n => n.TaskId);

        // The list orders by CreatedOnUtc descending and every filtered read pages over that order, so the
        // column earns an index of its own — unlike the other aggregates, whose lists order by a business
        // column (a task's due date, a project's code).
        builder.HasIndex(n => n.CreatedOnUtc);

        // IsDeleted carries the global query filter that hides a retracted note. Indexed because the filter is
        // in the WHERE clause of every read of this table, without exception.
        builder.HasIndex(n => n.IsDeleted);

        // Tag references → the shared tag-link mapping (TagLinkMapping): link rows in NoteTags, FK to Tags.
        // ClientNoAction, not the default cascade: a note is soft-deleted, and its tags survive retraction with it.
        builder.HasTags(n => n.Tags, "NoteId", onOwnerDelete: DeleteBehavior.ClientNoAction);

        // Attached documents → link rows in NoteDocuments, FK to Documents. ClientNoAction for the same reason as
        // the tags: a retracted note keeps its links. DocumentIds is a projection the mapper reads, not a column.
        builder.HasMany(n => n.Documents).WithOne().HasForeignKey("NoteId").OnDelete(DeleteBehavior.ClientNoAction);
        builder.Navigation(n => n.Documents).HasField("_documents").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Ignore(n => n.DocumentIds);

        builder.Ignore(n => n.DomainEvents);
    }
}

/// <summary>Join-table config for the note ↔ tag link, through the shared tag-link mapping: composite PK
/// (NoteId + TagId) and an FK to the Tags table.</summary>
public sealed class NoteTagConfiguration : IEntityTypeConfiguration<NoteTag>
{
    public void Configure(EntityTypeBuilder<NoteTag> builder) => builder.IsTagLink("NoteTags", "NoteId");
}

/// <summary>Join-table config for the note ↔ document link: composite PK (NoteId + DocumentId), the position the
/// caller sent, and an FK to Documents restricted on delete so a document cannot be hard-deleted from under a
/// note. Indexed on DocumentId for the document read's "notes this file is on" lookup.</summary>
public sealed class NoteDocumentConfiguration : IEntityTypeConfiguration<NoteDocument>
{
    public void Configure(EntityTypeBuilder<NoteDocument> builder)
    {
        builder.ToTable("NoteDocuments");
        builder.HasKey("NoteId", nameof(NoteDocument.DocumentId));
        builder.Property(l => l.Position).IsRequired();
        builder.HasOne<Document>().WithMany().HasForeignKey(l => l.DocumentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(l => l.DocumentId);
    }
}
