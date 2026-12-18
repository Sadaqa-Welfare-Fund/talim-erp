using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Search;
using static Talim.Erp.Srm.Application.UnitTests.Search.SearchRows;

namespace Talim.Erp.Srm.Application.UnitTests.Search;

/// <summary>
/// The pure row → hit projection (spec §3.3): the "first readable ancestor" walk, status display names, the
/// responsible user's fallback and the Notes/Documents-only excerpt.
/// </summary>
public class SearchHitMapperTests
{
    private static readonly SrmModule[] All = [.. Ardalis.SmartEnum.SmartEnum<SrmModule>.List];

    private static readonly Guid PartnerId = Guid.NewGuid();
    private static readonly Guid CampaignId = Guid.NewGuid();
    private static readonly Guid ProjectId = Guid.NewGuid();
    private static readonly Guid ContactId = Guid.NewGuid();
    private static readonly Guid TaskId = Guid.NewGuid();

    private static SrmModule[] AllBut(params SrmModule[] hidden) => [.. All.Except(hidden)];

    private static SearchAncestors Ancestors(
        SearchOwnerLinks[]? tasks = null, SearchOwnerLinks[]? projects = null, SearchOwnerLinks[]? contacts = null) =>
        new(
            (tasks ?? []).ToDictionary(l => l.Id),
            (projects ?? []).ToDictionary(l => l.Id),
            (contacts ?? []).ToDictionary(l => l.Id));

    private static InteractionEntityReference Ref(SrmModule type, Guid id) => new(type, id);

    // ---- parent walk ----------------------------------------------------------------------------------------

    [Fact]
    public void Partners_and_campaigns_have_no_parent()
    {
        Assert.Null(SearchHitMapper.ParentOf(Row(SrmModule.Partners), SearchAncestors.Empty, All));
        Assert.Null(SearchHitMapper.ParentOf(Row(SrmModule.Campaigns), SearchAncestors.Empty, All));
    }

    [Fact]
    public void A_contact_points_at_its_partner_when_readable()
    {
        var row = Row(SrmModule.Contacts, partner: PartnerId);

        Assert.Equal(Ref(SrmModule.Partners, PartnerId), SearchHitMapper.ParentOf(row, SearchAncestors.Empty, All));
        Assert.Null(SearchHitMapper.ParentOf(row, SearchAncestors.Empty, AllBut(SrmModule.Partners)));
    }

    [Fact]
    public void A_contact_without_a_partner_has_no_parent()
    {
        Assert.Null(SearchHitMapper.ParentOf(Row(SrmModule.Contacts), SearchAncestors.Empty, All));
    }

    [Fact]
    public void A_project_prefers_its_partner_over_its_campaign()
    {
        var row = Row(SrmModule.Projects, partner: PartnerId, campaign: CampaignId);

        Assert.Equal(Ref(SrmModule.Partners, PartnerId), SearchHitMapper.ParentOf(row, SearchAncestors.Empty, All));
    }

    [Fact]
    public void A_project_skips_an_unreadable_partner_to_its_campaign()
    {
        var row = Row(SrmModule.Projects, partner: PartnerId, campaign: CampaignId);

        Assert.Equal(
            Ref(SrmModule.Campaigns, CampaignId),
            SearchHitMapper.ParentOf(row, SearchAncestors.Empty, AllBut(SrmModule.Partners)));
    }

    [Fact]
    public void A_project_has_no_parent_when_no_ancestor_is_readable()
    {
        var row = Row(SrmModule.Projects, partner: PartnerId, campaign: CampaignId);

        Assert.Null(SearchHitMapper.ParentOf(
            row, SearchAncestors.Empty, AllBut(SrmModule.Partners, SrmModule.Campaigns)));
    }

    [Fact]
    public void A_task_points_at_its_readable_project()
    {
        var row = Row(SrmModule.Tasks, project: ProjectId);
        var ancestors = Ancestors(projects: [new(ProjectId, PartnerId, CampaignId, null, null)]);

        Assert.Equal(Ref(SrmModule.Projects, ProjectId), SearchHitMapper.ParentOf(row, ancestors, All));
    }

    [Fact]
    public void A_task_walks_past_an_unreadable_project_and_partner_to_the_campaign()
    {
        var row = Row(SrmModule.Tasks, project: ProjectId);
        var ancestors = Ancestors(projects: [new(ProjectId, PartnerId, CampaignId, null, null)]);

        Assert.Equal(
            Ref(SrmModule.Partners, PartnerId),
            SearchHitMapper.ParentOf(row, ancestors, AllBut(SrmModule.Projects)));
        Assert.Equal(
            Ref(SrmModule.Campaigns, CampaignId),
            SearchHitMapper.ParentOf(row, ancestors, AllBut(SrmModule.Projects, SrmModule.Partners)));
    }

    [Fact]
    public void A_task_on_a_contact_walks_to_the_contacts_partner()
    {
        var row = Row(SrmModule.Tasks, contact: ContactId);
        var ancestors = Ancestors(contacts: [new(ContactId, PartnerId, null, null, null)]);

        Assert.Equal(
            Ref(SrmModule.Partners, PartnerId),
            SearchHitMapper.ParentOf(row, ancestors, AllBut(SrmModule.Contacts)));
    }

    [Fact]
    public void A_note_on_a_task_walks_the_tasks_chain()
    {
        var row = Row(SrmModule.Notes, task: TaskId);
        var ancestors = Ancestors(
            tasks: [new(TaskId, null, null, ProjectId, null)],
            projects: [new(ProjectId, PartnerId, CampaignId, null, null)]);

        Assert.Equal(Ref(SrmModule.Tasks, TaskId), SearchHitMapper.ParentOf(row, ancestors, All));
        Assert.Equal(
            Ref(SrmModule.Projects, ProjectId),
            SearchHitMapper.ParentOf(row, ancestors, AllBut(SrmModule.Tasks)));
        Assert.Equal(
            Ref(SrmModule.Campaigns, CampaignId),
            SearchHitMapper.ParentOf(row, ancestors, AllBut(SrmModule.Tasks, SrmModule.Projects, SrmModule.Partners)));
    }

    [Fact]
    public void A_document_on_a_partner_points_at_the_partner()
    {
        var row = Row(SrmModule.Documents, partner: PartnerId);

        Assert.Equal(Ref(SrmModule.Partners, PartnerId), SearchHitMapper.ParentOf(row, SearchAncestors.Empty, All));
    }

    /// <summary>An owner missing from the ancestor lookup no longer exists (or is soft-deleted): the chain stops
    /// there, and a link to a record that is gone is never offered.</summary>
    [Fact]
    public void A_missing_owner_stops_the_chain()
    {
        var row = Row(SrmModule.Notes, contact: ContactId);

        Assert.Null(SearchHitMapper.ParentOf(row, SearchAncestors.Empty, All));
    }

    // ---- hit projection -------------------------------------------------------------------------------------

    [Fact]
    public void The_parent_carries_its_resolved_name()
    {
        var row = Row(SrmModule.Contacts, partner: PartnerId);
        var parent = Ref(SrmModule.Partners, PartnerId);
        var names = InteractionEntityNames.From(new Dictionary<InteractionEntityReference, string>
        {
            [parent] = "Clean Water Initiative Kenya",
        });

        var hit = SearchHitMapper.ToHit(row, parent, names, new Dictionary<Guid, string>(), []);

        Assert.NotNull(hit.Parent);
        Assert.Equal("Partners", hit.Parent.EntityType);
        Assert.Equal(PartnerId, hit.Parent.EntityId);
        Assert.Equal("Clean Water Initiative Kenya", hit.Parent.Name);
    }

    [Fact]
    public void An_unresolvable_parent_name_keeps_the_link()
    {
        var row = Row(SrmModule.Contacts, partner: PartnerId);

        var hit = SearchHitMapper.ToHit(
            row, Ref(SrmModule.Partners, PartnerId), InteractionEntityNames.Empty, new Dictionary<Guid, string>(), []);

        Assert.NotNull(hit.Parent);
        Assert.Equal(PartnerId, hit.Parent.EntityId);
        Assert.Null(hit.Parent.Name);
    }

    [Fact]
    public void No_parent_maps_to_null()
    {
        var hit = SearchHitMapper.ToHit(
            Row(SrmModule.Partners), null, InteractionEntityNames.Empty, new Dictionary<Guid, string>(), []);

        Assert.Null(hit.Parent);
    }

    [Fact]
    public void The_responsible_user_is_named_and_a_missing_one_falls_back_to_the_id()
    {
        var known = Guid.NewGuid();
        var missing = Guid.NewGuid();
        var users = new Dictionary<Guid, string> { [known] = "Amina Yusuf" };

        var named = SearchHitMapper.ToHit(
            Row(SrmModule.Projects, responsible: known), null, InteractionEntityNames.Empty, users, []);
        var fallback = SearchHitMapper.ToHit(
            Row(SrmModule.Projects, responsible: missing), null, InteractionEntityNames.Empty, users, []);
        var nobody = SearchHitMapper.ToHit(
            Row(SrmModule.Projects), null, InteractionEntityNames.Empty, users, []);

        Assert.Equal(known, named.Responsible!.Id);
        Assert.Equal("Amina Yusuf", named.Responsible.Name);
        Assert.Equal(missing, fallback.Responsible!.Id);
        Assert.Equal(missing.ToString(), fallback.Responsible.Name);
        Assert.Null(nobody.Responsible);
    }

    [Fact]
    public void The_row_columns_are_carried()
    {
        var id = Guid.NewGuid();
        var row = Row(SrmModule.Projects, id: id, title: "Borehole rehabilitation, Garissa",
            code: "2026-WASH-KE-07", status: "InProgress");

        var hit = SearchHitMapper.ToHit(row, null, InteractionEntityNames.Empty, new Dictionary<Guid, string>(), []);

        Assert.Equal("Projects", hit.EntityType);
        Assert.Equal(id, hit.EntityId);
        Assert.Equal("Borehole rehabilitation, Garissa", hit.Title);
        Assert.Equal("2026-WASH-KE-07", hit.Code);
        Assert.Equal("InProgress", hit.Status);
        Assert.Equal("In Progress", hit.StatusDisplayName);
        Assert.Equal(Updated, hit.UpdatedOnUtc);
    }

    [Fact]
    public void An_excerpt_is_built_for_documents_and_notes_only()
    {
        SearchToken[] tokens = [new("pump", false)];
        const string body = "Water pump repaired";

        var document = SearchHitMapper.ToHit(
            Row(SrmModule.Documents, body: body), null, InteractionEntityNames.Empty, new Dictionary<Guid, string>(),
            tokens);
        var project = SearchHitMapper.ToHit(
            Row(SrmModule.Projects, body: body), null, InteractionEntityNames.Empty, new Dictionary<Guid, string>(),
            tokens);
        var task = SearchHitMapper.ToHit(
            Row(SrmModule.Tasks, body: body), null, InteractionEntityNames.Empty, new Dictionary<Guid, string>(),
            tokens);

        Assert.Equal(body, document.Excerpt);
        Assert.Null(project.Excerpt);
        Assert.Null(task.Excerpt);
    }

    /// <summary>A note's first 120 characters are its title, shown separately: the excerpt starts after them.</summary>
    [Fact]
    public void A_notes_excerpt_skips_the_title()
    {
        var title = new string('t', 119) + " ";
        var body = title + "after the title comes the pump";

        var hit = SearchHitMapper.ToHit(
            Row(SrmModule.Notes, body: body), null, InteractionEntityNames.Empty, new Dictionary<Guid, string>(),
            [new SearchToken("pump", false)]);

        Assert.Equal("after the title comes the pump", hit.Excerpt);
    }
}
