using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Contacts.Aggregates;
using Talim.Erp.Srm.Domain.Documents.Aggregates;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Domain.PartnerAssessmentRatings.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.Search;

/// <summary>
/// The explicit allowlist that turns a changed tracker entry into the search key of the record whose
/// <c>SearchDocuments</c> row it feeds. Three kinds of entry resolve, checked in this order:
/// <list type="number">
///   <item>a searchable root → its own id;</item>
///   <item>an entity owned (through reference ownership) by a root → the root, read from the ownership FK;</item>
///   <item>a child table listed in <see cref="Links"/> (the tag links and <c>PartnerCountries</c>) → its owner,
///   read from the named FK — the original value for a <c>Deleted</c> row.</item>
/// </list>
/// Everything else resolves to nothing. <see cref="Ignored"/> names the tables that reference a root on purpose
/// without feeding it, each with its reason, so the model-walking test can tell a deliberate omission from a
/// forgotten one.
/// </summary>
internal static class SearchableTypeMap
{
    public static IReadOnlyDictionary<Type, SrmModule> Roots { get; } = new Dictionary<Type, SrmModule>
    {
        [typeof(Partner)] = SrmModule.Partners,
        [typeof(Contact)] = SrmModule.Contacts,
        [typeof(Campaign)] = SrmModule.Campaigns,
        [typeof(Project)] = SrmModule.Projects,
        [typeof(TaskItem)] = SrmModule.Tasks,
        [typeof(Note)] = SrmModule.Notes,
        [typeof(Document)] = SrmModule.Documents,
    };

    /// <summary>Child tables whose rows feed the owner's projected columns (tag ids, country ids), with the FK
    /// that names the owner.</summary>
    public static IReadOnlyDictionary<Type, (SrmModule Module, string OwnerForeignKey)> Links { get; } =
        new Dictionary<Type, (SrmModule Module, string OwnerForeignKey)>
        {
            [typeof(PartnerTag)] = (SrmModule.Partners, "PartnerId"),
            [typeof(ContactTag)] = (SrmModule.Contacts, "ContactId"),
            [typeof(CampaignTag)] = (SrmModule.Campaigns, "CampaignId"),
            [typeof(ProjectTag)] = (SrmModule.Projects, "ProjectId"),
            [typeof(TaskTag)] = (SrmModule.Tasks, "TaskItemId"),
            [typeof(NoteTag)] = (SrmModule.Notes, "NoteId"),
            [typeof(DocumentTag)] = (SrmModule.Documents, "DocumentId"),
            [typeof(PartnerCountry)] = (SrmModule.Partners, "PartnerId"),
        };

    /// <summary>Tables with an FK to a root that deliberately capture nothing — none feeds a projected column.</summary>
    public static IReadOnlyDictionary<Type, string> Ignored { get; } = new Dictionary<Type, string>
    {
        [typeof(PartnerProgramArea)] = "Program areas are not projected into the search row.",
        [typeof(PartnerRedFlag)] = "Red flags are not projected into the search row.",
        [typeof(ContactLanguage)] = "Spoken languages are not projected into the search row.",
        [typeof(NoteDocument)] = "Note attachments are not projected; the document's own row carries its parents.",
        [typeof(PartnerAssessmentRating)] =
            "Ratings are not projected; the score they produce lands on Partners.AssessmentScore, a root write.",
    };

    /// <summary>Whether an entity type resolves to a key at all. Used by the model-walking test.</summary>
    public static bool IsMapped(IReadOnlyEntityType entityType) =>
        (Roots.ContainsKey(entityType.ClrType) && !entityType.IsOwned())
        || OwningRoot(entityType) is not null
        || Links.ContainsKey(entityType.ClrType);

    public static bool TryResolve(EntityEntry entry, out SearchKey key)
    {
        var entityType = entry.Metadata;

        if (!entityType.IsOwned() && Roots.TryGetValue(entityType.ClrType, out var rootModule))
        {
            var id = Read(entry, entityType.FindPrimaryKey()!.Properties.Single().Name);
            return Found(rootModule, id, out key);
        }

        if (OwningRoot(entityType) is { } owner)
        {
            var id = Read(entry, entityType.FindOwnership()!.Properties.Single().Name);
            return Found(owner.Module, id, out key);
        }

        if (Links.TryGetValue(entityType.ClrType, out var link))
        {
            var id = Read(entry, link.OwnerForeignKey);
            return Found(link.Module, id, out key);
        }

        key = default;
        return false;
    }

    /// <summary>
    /// The root an owned type hangs off, when every step up the ownership chain is a single-column reference
    /// ownership. Under reference ownership the dependent shares its owner's key, so the FK value at each level is
    /// the root's id. A collection-owned link would carry a composite key and is deliberately not resolved, so the
    /// model test flags it instead.
    /// </summary>
    private static (SrmModule Module, IReadOnlyEntityType Root)? OwningRoot(IReadOnlyEntityType entityType)
    {
        var current = entityType;
        while (current.FindOwnership() is { } ownership)
        {
            if (!ownership.IsUnique || ownership.Properties.Count != 1)
            {
                return null;
            }

            current = ownership.PrincipalEntityType;
        }

        if (ReferenceEquals(current, entityType) || !Roots.TryGetValue(current.ClrType, out var module))
        {
            return null;
        }

        return (module, current);
    }

    private static object? Read(EntityEntry entry, string propertyName)
    {
        var property = entry.Property(propertyName);
        return entry.State == EntityState.Deleted ? property.OriginalValue : property.CurrentValue;
    }

    private static bool Found(SrmModule module, object? id, out SearchKey key)
    {
        if (id is Guid guid && guid != Guid.Empty)
        {
            key = new SearchKey(module, guid);
            return true;
        }

        key = default;
        return false;
    }
}
