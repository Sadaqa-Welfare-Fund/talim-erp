using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Aggregates;
using Talim.Erp.Srm.Domain.Documents.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Infrastructure.Persistence.Configurations;

public sealed class DocumentConfiguration : IEntityTypeConfiguration<Document>
{
    public void Configure(EntityTypeBuilder<Document> builder)
    {
        builder.ToTable("Documents");
        builder.HasKey(d => d.Id);

        builder.Property(d => d.Title).HasMaxLength(Document.MaxTitleLength).IsRequired();
        builder.Property(d => d.Description).HasMaxLength(Document.MaxDescriptionLength);

        builder.Property(d => d.StorageKey).HasMaxLength(Document.MaxStorageKeyLength).IsRequired();
        builder.Property(d => d.OriginalFileName).HasMaxLength(Document.MaxOriginalFileNameLength).IsRequired();
        builder.Property(d => d.ContentType).HasMaxLength(Document.MaxContentTypeLength).IsRequired();
        builder.Property(d => d.SizeBytes).IsRequired();

        // UploadedByUserId is a bare local user id — required, but with NO foreign key: it names a user in the
        // Identity module, which this DbContext cannot reach. Existence is checked through IUserDirectory before
        // the write, the same way a note's author and a task's assignee are.
        builder.Property(d => d.UploadedByUserId).IsRequired();

        // The document type is a catalogue row in this same module, so unlike the uploader it does carry a real
        // foreign key. Restricted on delete: a retired type is deactivated, never removed, and the constraint is
        // what holds anyone to that.
        builder.HasOne<DocumentType>().WithMany().HasForeignKey(d => d.DocumentTypeId)
            .OnDelete(DeleteBehavior.Restrict).IsRequired();

        // Scalar reference-by-id FKs, restricted on delete so an owner cannot vanish out from under the
        // documents filed against it. Exactly one of the five is set — the rule lives in the aggregate, not in a
        // check constraint.
        builder.HasOne<PartnerAggregate>().WithMany().HasForeignKey(d => d.PartnerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Campaign>().WithMany().HasForeignKey(d => d.CampaignId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Project>().WithMany().HasForeignKey(d => d.ProjectId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ContactAggregate>().WithMany().HasForeignKey(d => d.ContactId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<TaskItem>().WithMany().HasForeignKey(d => d.TaskId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(d => d.DocumentTypeId);
        builder.HasIndex(d => d.PartnerId);
        builder.HasIndex(d => d.CampaignId);
        builder.HasIndex(d => d.ProjectId);
        builder.HasIndex(d => d.ContactId);
        builder.HasIndex(d => d.TaskId);
        builder.HasIndex(d => d.UploadedByUserId);

        // Belt and braces over a key the server generates and never reuses. Collision is already impossible by
        // construction; this exists so a defect in key generation surfaces here, as a failed write, rather than
        // as two records quietly sharing one file.
        builder.HasIndex(d => d.StorageKey).IsUnique();

        // The list orders by CreatedOnUtc descending and every filtered read pages over that order, so the
        // column earns an index of its own — the same reason NoteConfiguration indexes it.
        builder.HasIndex(d => d.CreatedOnUtc);

        // IsDeleted carries the query filter that hides a removed document. Applied centrally by
        // SoftDeleteQueryFilterConvention rather than declared here — indexed because that filter is in the
        // WHERE clause of every read of this table, without exception.
        builder.HasIndex(d => d.IsDeleted);

        // The describing fields are editable, so two edits can race the same row. Map PostgreSQL's system xmin
        // column as an optimistic-concurrency token so the loser gets a DbUpdateConcurrencyException instead of
        // silently overwriting the winner. xmin already exists on every row — no entity property, no new column,
        // no migration. Expressed with core EF fluent API (the equivalent of Npgsql's UseXminAsConcurrencyToken),
        // matching how Identity's AuthzMapVersionConfiguration does it.
        builder.Property<uint>("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate()
            .IsConcurrencyToken();

        // Tag references → the shared tag-link mapping (TagLinkMapping): link rows in DocumentTags, FK to Tags.
        // ClientNoAction, not the default cascade: a document is soft-deleted, and its tags survive removal with
        // it — the by-id read loads them, so a cascade here would hard-delete them on every removal.
        builder.HasTags(d => d.Tags, "DocumentId", onOwnerDelete: DeleteBehavior.ClientNoAction);

        builder.Ignore(d => d.DomainEvents);
    }
}

/// <summary>Join-table config for the document ↔ tag link, through the shared tag-link mapping: composite PK
/// (DocumentId + TagId) and an FK to the Tags table.</summary>
public sealed class DocumentTagConfiguration : IEntityTypeConfiguration<DocumentTag>
{
    public void Configure(EntityTypeBuilder<DocumentTag> builder) => builder.IsTagLink("DocumentTags", "DocumentId");
}
