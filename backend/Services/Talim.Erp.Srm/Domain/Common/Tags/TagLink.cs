namespace Talim.Erp.Srm.Domain.Common.Tags;

/// <summary>
/// The shape every record ↔ tag reference shares: a link child of its owning aggregate carrying only the tag's
/// id (reference-by-id — the owner never navigates into the Tag aggregate). Each taggable aggregate derives its
/// own sealed link (<c>TaskTag</c>, …) persisted in its own join table, so the owner keeps a real foreign key,
/// cascade and soft-delete filter.
/// <para>
/// <strong>Never map this base as an entity type.</strong> A <c>DbSet&lt;TagLink&gt;</c> or an
/// <c>Entity&lt;TagLink&gt;()</c> call would fold every link into one TPH table — the polymorphic
/// <c>EntityTags</c> table this design rejects, arriving by accident. A model test guards it.
/// </para>
/// </summary>
public abstract class TagLink
{
    protected TagLink()
    {
    }

    protected TagLink(Guid tagId) => TagId = tagId;

    public Guid TagId { get; private set; }
}
