using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.Persistence.Configurations;

public sealed class DocumentTypeConfiguration : IEntityTypeConfiguration<DocumentType>
{
    public void Configure(EntityTypeBuilder<DocumentType> builder)
    {
        builder.ToTable("DocumentTypes");
        builder.HasKey(d => d.Id);

        builder.Property(d => d.Name).HasMaxLength(DocumentType.MaxNameLength).IsRequired();
        builder.Property(d => d.Description).HasMaxLength(DocumentType.MaxDescriptionLength);
        builder.Property(d => d.IsActive).IsRequired();

        // Case-insensitive name uniqueness, enforced by the database rather than only checked before writing.
        //
        // A plain unique index on "Name" is case-SENSITIVE in Postgres, so it treats `MoU` and `mou` as two
        // keys — while the application treats them as one, comparing on Name.ToLower() and de-duplicating on
        // ToLowerInvariant(). Two concurrent creates could each find nothing and each insert, leaving a
        // duplicate the reads never surface (they use FirstOrDefault, not Single).
        //
        // Note the contrast with `Code` on the catalogues that carry one: an ISO code is canonicalised by its
        // aggregate (Trim().ToUpperInvariant()) before it is stored, so a plain unique index there already IS
        // the invariant. A display name cannot be canonicalised — a curator who types `MoU` must read back
        // `MoU` — which is why it needs this instead. `catalogues` states the rule.
        //
        // The shadow column is derived and never read into the domain; it exists to be indexed. It is not
        // queried either: the lookup specifications live in Domain and may not name an EF shadow property.
        builder.Property<string>("NormalizedName")
            .HasMaxLength(DocumentType.MaxNameLength)
            .HasComputedColumnSql("lower(\"Name\")", stored: true);

        builder.HasIndex("NormalizedName").IsUnique();

        builder.Ignore(d => d.DomainEvents);
    }
}
