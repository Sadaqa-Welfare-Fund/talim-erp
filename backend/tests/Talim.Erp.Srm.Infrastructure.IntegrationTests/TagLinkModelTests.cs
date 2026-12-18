using Microsoft.EntityFrameworkCore;
using Talim.Erp.SharedKernel.Auditing;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Common.Tags;
using Talim.Erp.Srm.Domain.Contacts.Aggregates;
using Talim.Erp.Srm.Domain.Notes.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Infrastructure.Persistence;
using TagAggregate = Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates.Tag;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Guards the shared tag-link mapping at the model level. Needs no database: the model and the migrations
/// snapshot are compared in memory.
/// <para>
/// The base class must never become an entity type — that would fold every link into one TPH table, the
/// polymorphic design rejected on purpose. And the composite key order is part of the schema: inverting it
/// produces a real migration, which a refactor must not.
/// </para>
/// </summary>
public sealed class TagLinkModelTests
{
    private static SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>()
            .UseNpgsql("Host=localhost;Database=model-only")
            .Options);

    [Fact]
    public void TagLink_base_is_not_an_entity_type()
    {
        using var context = CreateContext();

        Assert.Null(context.Model.FindEntityType(typeof(TagLink)));
        Assert.Null(context.Model.FindEntityType(typeof(TaskTag))!.BaseType);
    }

    [Fact]
    public void TaskTags_key_is_task_then_tag()
    {
        using var context = CreateContext();
        var link = context.Model.FindEntityType(typeof(TaskTag))!;

        Assert.Equal("TaskTags", link.GetTableName());
        Assert.Equal(["TaskItemId", nameof(TaskTag.TagId)], link.FindPrimaryKey()!.Properties.Select(p => p.Name));
    }

    [Fact]
    public void PartnerTags_key_is_partner_then_tag()
    {
        using var context = CreateContext();
        var link = context.Model.FindEntityType(typeof(PartnerTag))!;

        Assert.Null(link.BaseType);
        Assert.Equal("PartnerTags", link.GetTableName());
        Assert.Equal(["PartnerId", nameof(PartnerTag.TagId)], link.FindPrimaryKey()!.Properties.Select(p => p.Name));
    }

    [Fact]
    public void ContactTags_key_is_contact_then_tag()
    {
        using var context = CreateContext();
        var link = context.Model.FindEntityType(typeof(ContactTag))!;

        Assert.Null(link.BaseType);
        Assert.Equal("ContactTags", link.GetTableName());
        Assert.Equal(["ContactId", nameof(ContactTag.TagId)], link.FindPrimaryKey()!.Properties.Select(p => p.Name));
    }

    [Fact]
    public void CampaignTags_key_is_campaign_then_tag()
    {
        using var context = CreateContext();
        var link = context.Model.FindEntityType(typeof(CampaignTag))!;

        Assert.Null(link.BaseType);
        Assert.Equal("CampaignTags", link.GetTableName());
        Assert.Equal(["CampaignId", nameof(CampaignTag.TagId)], link.FindPrimaryKey()!.Properties.Select(p => p.Name));
    }

    [Fact]
    public void NoteTags_key_is_note_then_tag()
    {
        using var context = CreateContext();
        var link = context.Model.FindEntityType(typeof(NoteTag))!;

        Assert.Null(link.BaseType);
        Assert.Equal("NoteTags", link.GetTableName());
        Assert.Equal(["NoteId", nameof(NoteTag.TagId)], link.FindPrimaryKey()!.Properties.Select(p => p.Name));
    }

    /// <summary>Every mapped tag link, so the guards below cover an aggregate added later without a new test.</summary>
    private static IReadOnlyList<Microsoft.EntityFrameworkCore.Metadata.IEntityType> TagLinkTypes(SrmDbContext context) =>
        context.Model.GetEntityTypes().Where(t => typeof(TagLink).IsAssignableFrom(t.ClrType)).ToList();

    [Fact]
    public void Every_tag_link_is_keyed_by_its_owner_then_the_tag()
    {
        using var context = CreateContext();
        var links = TagLinkTypes(context);

        Assert.Equal(7, links.Count);
        Assert.All(links, link =>
        {
            var owner = link.GetForeignKeys().Single(fk => fk.PrincipalEntityType.ClrType != typeof(TagAggregate));
            var ownerName = owner.PrincipalEntityType.ClrType.Name;

            Assert.Null(link.BaseType);
            Assert.Equal($"{(ownerName == "TaskItem" ? "Task" : ownerName)}Tags", link.GetTableName());
            Assert.Equal(
                [owner.Properties.Single().Name, nameof(TagLink.TagId)],
                link.FindPrimaryKey()!.Properties.Select(p => p.Name));
        });
    }

    [Fact]
    public void A_soft_deletable_owner_leaves_its_tag_links_alone()
    {
        // Soft delete does not cascade: with the links tracked, a Cascade owner FK would hard-delete the tags of a
        // record that is meant to survive its removal. HasTags defaults to Cascade, so this is what catches an
        // aggregate that forgets to pass ClientNoAction.
        using var context = CreateContext();

        Assert.All(TagLinkTypes(context), link =>
        {
            var owner = link.GetForeignKeys().Single(fk => fk.PrincipalEntityType.ClrType != typeof(TagAggregate));
            var expected = typeof(ISoftDelete).IsAssignableFrom(owner.PrincipalEntityType.ClrType)
                ? DeleteBehavior.ClientNoAction
                : DeleteBehavior.Cascade;

            Assert.Equal(expected, owner.DeleteBehavior);
        });
    }

    [Fact]
    public void Model_has_no_pending_changes_against_the_migrations()
    {
        using var context = CreateContext();

        Assert.False(context.Database.HasPendingModelChanges());
    }
}
