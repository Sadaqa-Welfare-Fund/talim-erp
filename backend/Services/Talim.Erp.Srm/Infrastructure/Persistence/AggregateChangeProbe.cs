using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Domain.Common.Tags;

namespace Talim.Erp.Srm.Infrastructure.Persistence;

/// <summary>
/// The change-tracker implementation of <see cref="IAggregateChangeProbe"/>.
/// <para>
/// <c>DbContext.Entry</c> runs change detection for the entity before returning, so the modified flags are
/// current at the moment of the call rather than as of the last save. Nothing is queried — the loaded values
/// are the ones the context read when the aggregate came into the unit of work.
/// </para>
/// <para>
/// An entity the context is not tracking gets an entry in the <c>Detached</c> state, whose properties are never
/// marked modified. That reads as "nothing detected", which is exactly the answer the contract promises for
/// something it cannot see, so there is no special case here for it.
/// </para>
/// <para>
/// <strong>Tag links are the one collection it reports.</strong> A navigation whose element derives from
/// <see cref="TagLink"/> is named when the tracker holds a link row of that navigation's owner in the
/// <c>Added</c> or <c>Deleted</c> state. That is a real change and only a real change because
/// <see cref="TagLinks.Replace"/> diffs: an unchanged set adds and deletes nothing. Every taggable aggregate gets
/// this for free; other collections (operating countries, languages) stay unseen, as the contract says.
/// </para>
/// </summary>
public sealed class AggregateChangeProbe(SrmDbContext dbContext) : IAggregateChangeProbe
{
    private readonly SrmDbContext _dbContext = dbContext;

    public IReadOnlyCollection<string> ModifiedPropertyNames<TAggregate>(TAggregate aggregate)
        where TAggregate : class
    {
        var entry = _dbContext.Entry(aggregate);

        var names = entry.Properties
            .Where(property => property.IsModified)
            .Select(property => property.Metadata.Name)
            .ToList();

        if (entry.State == EntityState.Detached)
        {
            return names;
        }

        var tagNavigations = entry.Collections.Where(IsTagLinkNavigation).ToList();
        if (tagNavigations.Count == 0)
        {
            return names;
        }

        // One pass over the tracker (one DetectChanges) for every tag navigation, not one per navigation.
        var changedLinks = _dbContext.ChangeTracker.Entries()
            .Where(link => link.Entity is TagLink && link.State is EntityState.Added or EntityState.Deleted)
            .ToList();

        names.AddRange(tagNavigations
            .Where(collection => TagLinksChanged(entry, collection, changedLinks))
            .Select(collection => collection.Metadata.Name));

        return names;
    }

    private static bool IsTagLinkNavigation(CollectionEntry collection) =>
        typeof(TagLink).IsAssignableFrom(collection.Metadata.TargetEntityType.ClrType);

    /// <summary>
    /// Reads the tracker rather than the collection: a removed link is no longer in the owner's list, but it is
    /// still tracked as <c>Deleted</c>. The link's foreign key ties it back to this owner, so another aggregate's
    /// tag edit in the same unit of work is not reported here.
    /// </summary>
    private static bool TagLinksChanged(
        EntityEntry owner, CollectionEntry collection, IReadOnlyList<EntityEntry> changedLinks)
    {
        var foreignKey = ((INavigation)collection.Metadata).ForeignKey;
        var ownerKey = foreignKey.PrincipalKey.Properties
            .Select(property => owner.Property(property.Name).CurrentValue)
            .ToList();
        var linkType = collection.Metadata.TargetEntityType;

        return changedLinks
            .Where(link => link.Metadata == linkType)
            .Any(link => foreignKey.Properties
                .Select(property => link.Property(property.Name).CurrentValue)
                .SequenceEqual(ownerKey));
    }
}
