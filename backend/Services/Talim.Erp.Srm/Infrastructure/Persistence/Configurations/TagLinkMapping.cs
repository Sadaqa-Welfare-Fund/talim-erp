using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Talim.Erp.Srm.Domain.Common.Tags;
using TagAggregate = Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates.Tag;

namespace Talim.Erp.Srm.Infrastructure.Persistence.Configurations;

/// <summary>
/// The one mapping of a record's tag references, in two halves because each half configures a different entity:
/// <see cref="HasTags{TOwner,TLink}"/> runs in the owner's configuration and <see cref="IsTagLink{TLink}"/> in the
/// link's. A single owner-side call cannot reach the link's builder without EF's internal API (EF1001), which
/// <c>TreatWarningsAsErrors</c> turns into a broken build.
/// <para>
/// Convention per taggable aggregate: table <c>&lt;Owner&gt;Tags</c>, owner FK <c>&lt;Owner&gt;Id</c>, composite
/// key (owner FK, TagId) in that order — the order is schema, and inverting it is a real migration.
/// </para>
/// </summary>
public static class TagLinkMapping
{
    /// <summary>
    /// Owner side. Mapped through the read-only navigation rather than the backing-field name: EF can only
    /// translate a predicate over the navigation, which the list tag filter needs. The backing field stays the
    /// write surface (<see cref="PropertyAccessMode.Field"/>), so nothing mutates through the navigation. The
    /// in-memory id projection is ignored — it is not a column. Deleting the owner deletes its links.
    /// <para>
    /// <strong>A soft-deletable owner passes <see cref="DeleteBehavior.ClientNoAction"/>.</strong> Soft delete
    /// does not cascade (AGENTS.md): with the links tracked, the default cascade marks them deleted the moment the
    /// owner is removed, and <c>SoftDeleteInterceptor</c> only turns the owner's own delete into an update — so a
    /// retraction would hard-delete the tags of a record that is meant to survive. The policy is that links
    /// survive with their soft-deleted owner; <c>ClientNoAction</c> keeps EF's hands off them, and the database
    /// refuses a real delete of an owner that still carries tags.
    /// </para>
    /// </summary>
    public static EntityTypeBuilder<TOwner> HasTags<TOwner, TLink>(
        this EntityTypeBuilder<TOwner> builder,
        Expression<Func<TOwner, IEnumerable<TLink>?>> tags,
        string ownerForeignKey,
        string backingField = "_tags",
        string idProjection = "TagIds",
        DeleteBehavior onOwnerDelete = DeleteBehavior.Cascade)
        where TOwner : class
        where TLink : TagLink
    {
        builder.HasMany(tags)
            .WithOne()
            .HasForeignKey(ownerForeignKey)
            .OnDelete(onOwnerDelete);
        builder.Navigation(tags).HasField(backingField).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Ignore(idProjection);
        return builder;
    }

    /// <summary>
    /// Link side: its own join table, keyed by owner and tag together so the same tag cannot be attached twice
    /// (backing up <see cref="TagLinks.Normalize"/>), with an FK to the Tags catalogue and no inverse navigation.
    /// <see cref="DeleteBehavior.Restrict"/>: a tag in use cannot be deleted — tags are retired, not removed. The
    /// tag-id index serves "which records carry this tag" lookups.
    /// </summary>
    public static EntityTypeBuilder<TLink> IsTagLink<TLink>(
        this EntityTypeBuilder<TLink> builder,
        string tableName,
        string ownerForeignKey)
        where TLink : TagLink
    {
        builder.ToTable(tableName);
        builder.HasKey(ownerForeignKey, nameof(TagLink.TagId));
        builder.HasOne<TagAggregate>().WithMany().HasForeignKey(link => link.TagId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(link => link.TagId);
        return builder;
    }
}
