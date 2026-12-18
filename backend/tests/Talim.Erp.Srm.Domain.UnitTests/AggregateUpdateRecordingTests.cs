using Talim.Erp.Srm.Domain.Campaigns.Events;
using Talim.Erp.Srm.Domain.Campaigns.ValueObjects;
using Talim.Erp.Srm.Domain.Contacts.Events;
using Talim.Erp.Srm.Domain.Partners.Events;
using Talim.Erp.Srm.Domain.Projects.Enums;
using Talim.Erp.Srm.Domain.Projects.Events;
using Talim.Erp.Srm.Domain.Projects.ValueObjects;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;
using Talim.Erp.Srm.Domain.Tasks.Events;
using CampaignAggregate = Talim.Erp.Srm.Domain.Campaigns.Aggregates.Campaign;
using ProjectAggregate = Talim.Erp.Srm.Domain.Projects.Aggregates.Project;

namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>
/// The rule every aggregate obeys when it records an edit, asserted once per aggregate rather than once
/// overall — because the part that differs is each aggregate's list of fields that already announce
/// themselves, and a list copied from the neighbour and left unedited would pass a shared test.
/// <para>
/// Three branches, and the two that look alike are the ones worth separating:
/// </para>
/// <list type="bullet">
///   <item><description>nothing detected → recorded anyway, with no field names (the edit was real; detection
///   could not see it)</description></item>
///   <item><description>everything detected already has its own event → not recorded (its row exists)</description></item>
///   <item><description>partly excluded → recorded, naming only the remainder</description></item>
/// </list>
/// </summary>
public class AggregateUpdateRecordingTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static T SingleEvent<T>(IEnumerable<object> events) => Assert.Single(events.OfType<T>());

    private static bool NoEvent<T>(IEnumerable<object> events) => !events.OfType<T>().Any();

    // ── Partner: the profile edit, which excludes nothing ────────────────────

    [Fact]
    public void PartnerProfile_DetectedNothing_IsRecordedWithNoFields()
    {
        var partner = PartnerTestData.ValidPartner();

        partner.RecordProfileUpdated(Now, []);

        var recorded = SingleEvent<PartnerProfileUpdatedDomainEvent>(partner.DomainEvents);
        Assert.Empty(recorded.ChangedFields);
        Assert.Equal(Now, recorded.OccurredOnUtc);
    }

    /// <summary>The profile setters raise nothing of their own, so nothing it detects can be excluded — every
    /// field it sees is reported.</summary>
    [Fact]
    public void PartnerProfile_ExcludesNothing()
    {
        var partner = PartnerTestData.ValidPartner();

        partner.RecordProfileUpdated(Now, ["Name", "Website", "DueDiligenceStatus"]);

        var recorded = SingleEvent<PartnerProfileUpdatedDomainEvent>(partner.DomainEvents);
        Assert.Equal(["Name", "Website", "DueDiligenceStatus"], recorded.ChangedFields);
    }

    /// <summary>Tags have no event of their own, so a tag-only profile edit is recorded by name.</summary>
    [Fact]
    public void PartnerProfile_TagsAlone_AreNamed()
    {
        var partner = PartnerTestData.ValidPartner();

        partner.RecordProfileUpdated(Now, [nameof(partner.Tags)]);

        Assert.Equal(["Tags"], SingleEvent<PartnerProfileUpdatedDomainEvent>(partner.DomainEvents).ChangedFields);
    }

    // ── Partner: the compliance edit, which excludes DueDiligenceStatus ──────

    [Fact]
    public void PartnerCompliance_DetectedNothing_IsRecordedWithNoFields()
    {
        var partner = PartnerTestData.ValidPartner();

        partner.RecordComplianceUpdated(Now, []);

        Assert.Empty(SingleEvent<PartnerComplianceUpdatedDomainEvent>(partner.DomainEvents).ChangedFields);
    }

    [Fact]
    public void PartnerCompliance_OnlyTheDueDiligenceStatus_IsNotRecorded()
    {
        var partner = PartnerTestData.ValidPartner();

        partner.RecordComplianceUpdated(Now, ["DueDiligenceStatus"]);

        Assert.True(NoEvent<PartnerComplianceUpdatedDomainEvent>(partner.DomainEvents));
    }

    [Fact]
    public void PartnerCompliance_TheDueDiligenceStamp_IsNotRecorded()
    {
        // The who/when pair moves with the status, and the status already has its own row.
        var partner = PartnerTestData.ValidPartner();

        partner.RecordComplianceUpdated(
            Now, ["DueDiligenceStatus", "DueDiligenceChangedOnUtc", "DueDiligenceChangedByUserId"]);

        Assert.True(NoEvent<PartnerComplianceUpdatedDomainEvent>(partner.DomainEvents));
    }

    [Fact]
    public void PartnerCompliance_MixedEdit_NamesOnlyTheRemainder()
    {
        var partner = PartnerTestData.ValidPartner();

        partner.RecordComplianceUpdated(Now, ["DueDiligenceStatus", "RiskLevel"]);

        Assert.Equal(
            ["RiskLevel"],
            SingleEvent<PartnerComplianceUpdatedDomainEvent>(partner.DomainEvents).ChangedFields);
    }

    /// <summary>The profile and the compliance edit are separate acts and must stay separately answerable —
    /// neither method may raise the other's event.</summary>
    [Fact]
    public void PartnerEdits_AreTwoDistinctEvents()
    {
        var profileOnly = PartnerTestData.ValidPartner();
        profileOnly.RecordProfileUpdated(Now, ["Name"]);
        Assert.True(NoEvent<PartnerComplianceUpdatedDomainEvent>(profileOnly.DomainEvents));

        var complianceOnly = PartnerTestData.ValidPartner();
        complianceOnly.RecordComplianceUpdated(Now, ["RiskLevel"]);
        Assert.True(NoEvent<PartnerProfileUpdatedDomainEvent>(complianceOnly.DomainEvents));
    }

    // ── Contact: excludes PartnerId and PrimaryForPartnerId ──────────────────

    [Fact]
    public void Contact_DetectedNothing_IsRecordedWithNoFields()
    {
        var contact = ContactTestData.ValidContact();

        contact.RecordUpdated(Now, []);

        Assert.Empty(SingleEvent<ContactUpdatedDomainEvent>(contact.DomainEvents).ChangedFields);
    }

    /// <summary><c>LinkToPartner</c> raises an event for the link and another for the primary marker it drops,
    /// so an edit that moved only those two is already fully recorded.</summary>
    [Theory]
    [InlineData("PartnerId")]
    [InlineData("PrimaryForPartnerId")]
    public void Contact_OnlyALinkField_IsNotRecorded(string field)
    {
        var contact = ContactTestData.ValidContact();

        contact.RecordUpdated(Now, [field]);

        Assert.True(NoEvent<ContactUpdatedDomainEvent>(contact.DomainEvents));
    }

    [Fact]
    public void Contact_MixedEdit_NamesOnlyTheRemainder()
    {
        var contact = ContactTestData.ValidContact();

        contact.RecordUpdated(Now, ["PartnerId", "PrimaryForPartnerId", "JobTitle"]);

        Assert.Equal(["JobTitle"], SingleEvent<ContactUpdatedDomainEvent>(contact.DomainEvents).ChangedFields);
    }

    [Fact]
    public void Contact_TagsAlone_AreNamed()
    {
        var contact = ContactTestData.ValidContact();

        contact.RecordUpdated(Now, [nameof(contact.Tags)]);

        Assert.Equal(["Tags"], SingleEvent<ContactUpdatedDomainEvent>(contact.DomainEvents).ChangedFields);
    }

    // ── Campaign: excludes ManagerUserId ─────────────────────────────────────

    private static CampaignAggregate NewCampaign() =>
        CampaignAggregate.Create(
            "Winter Appeal", Now, Guid.NewGuid(),
            CampaignPeriod.Create(
                new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero)));

    [Fact]
    public void Campaign_DetectedNothing_IsRecordedWithNoFields()
    {
        var campaign = NewCampaign();

        campaign.RecordUpdated(Now, []);

        Assert.Empty(SingleEvent<CampaignUpdatedDomainEvent>(campaign.DomainEvents).ChangedFields);
    }

    [Fact]
    public void Campaign_OnlyTheManager_IsNotRecorded()
    {
        var campaign = NewCampaign();

        campaign.RecordUpdated(Now, ["ManagerUserId"]);

        Assert.True(NoEvent<CampaignUpdatedDomainEvent>(campaign.DomainEvents));
    }

    /// <summary>Tags have no event of their own, so a tag-only edit is recorded by name.</summary>
    [Fact]
    public void Campaign_TagsAlone_AreNamed()
    {
        var campaign = NewCampaign();

        campaign.RecordUpdated(Now, [nameof(campaign.Tags)]);

        Assert.Equal(["Tags"], SingleEvent<CampaignUpdatedDomainEvent>(campaign.DomainEvents).ChangedFields);
    }

    [Fact]
    public void Campaign_MixedEdit_NamesOnlyTheRemainder()
    {
        var campaign = NewCampaign();

        campaign.RecordUpdated(Now, ["ManagerUserId", "Name"]);

        Assert.Equal(["Name"], SingleEvent<CampaignUpdatedDomainEvent>(campaign.DomainEvents).ChangedFields);
    }

    // ── Project: excludes ManagerUserId ──────────────────────────────────────

    private static ProjectAggregate NewProject() => ProjectAggregate.Create(
        "Winter Shelter", "2026-RAM-YEM-01", 2026, 1, Now, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
        Guid.NewGuid(),
        ProjectPeriod.Create(new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero), new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero)),
        ProjectPriority.High, Guid.NewGuid(), 1.5m);

    [Fact]
    public void Project_DetectedNothing_IsRecordedWithNoFields()
    {
        var project = NewProject();

        project.RecordUpdated(Now, []);

        Assert.Empty(SingleEvent<ProjectUpdatedDomainEvent>(project.DomainEvents).ChangedFields);
    }

    [Fact]
    public void Project_OnlyTheManager_IsNotRecorded()
    {
        var project = NewProject();

        project.RecordUpdated(Now, ["ManagerUserId"]);

        Assert.True(NoEvent<ProjectUpdatedDomainEvent>(project.DomainEvents));
    }

    /// <summary>Tags have no event of their own, so a tag-only edit is recorded by name.</summary>
    [Fact]
    public void Project_TagsAlone_AreNamed()
    {
        var project = NewProject();

        project.RecordUpdated(Now, [nameof(project.Tags)]);

        Assert.Equal(["Tags"], SingleEvent<ProjectUpdatedDomainEvent>(project.DomainEvents).ChangedFields);
    }

    [Fact]
    public void Project_MixedEdit_NamesOnlyTheRemainder()
    {
        var project = NewProject();

        project.RecordUpdated(Now, ["ManagerUserId", "Title"]);

        Assert.Equal(["Title"], SingleEvent<ProjectUpdatedDomainEvent>(project.DomainEvents).ChangedFields);
    }

    // ── Task: excludes AssigneeUserId ────────────────────────────────────────

    private static TaskItem NewTask() => TaskItem.Create(
        "Review partner application", Now.AddDays(7), Now, Guid.NewGuid(), Guid.NewGuid(),
        TaskItemPriority.Medium, partnerId: Guid.NewGuid());

    [Fact]
    public void Task_DetectedNothing_IsRecordedWithNoFields()
    {
        var task = NewTask();

        task.RecordUpdated(Now, []);

        Assert.Empty(SingleEvent<TaskUpdatedDomainEvent>(task.DomainEvents).ChangedFields);
    }

    [Fact]
    public void Task_OnlyTheAssignee_IsNotRecorded()
    {
        var task = NewTask();

        task.RecordUpdated(Now, ["AssigneeUserId"]);

        Assert.True(NoEvent<TaskUpdatedDomainEvent>(task.DomainEvents));
    }

    [Fact]
    public void Task_MixedEdit_NamesOnlyTheRemainder()
    {
        var task = NewTask();

        task.RecordUpdated(Now, ["AssigneeUserId", "Title", "DueAt"]);

        Assert.Equal(["Title", "DueAt"], SingleEvent<TaskUpdatedDomainEvent>(task.DomainEvents).ChangedFields);
    }

    /// <summary>Tags have no event of their own, so a tag-only edit — which the change probe reports as
    /// <c>Tags</c> — must be recorded by name rather than excluded like the assignee.</summary>
    [Fact]
    public void Task_TagsAlone_AreNamed()
    {
        var task = NewTask();

        task.RecordUpdated(Now, [nameof(TaskItem.Tags)]);

        Assert.Equal(["Tags"], SingleEvent<TaskUpdatedDomainEvent>(task.DomainEvents).ChangedFields);
    }

    /// <summary>Each aggregate excludes its own field and no other's. A deny-list copied from the neighbour and
    /// left unedited passes every test above and fails this one.</summary>
    [Fact]
    public void EachAggregateExcludesOnlyItsOwnField()
    {
        var campaign = NewCampaign();
        campaign.RecordUpdated(Now, ["AssigneeUserId", "PartnerId"]);
        Assert.Equal(
            ["AssigneeUserId", "PartnerId"],
            SingleEvent<CampaignUpdatedDomainEvent>(campaign.DomainEvents).ChangedFields);

        var task = NewTask();
        task.RecordUpdated(Now, ["ManagerUserId", "PartnerId"]);
        Assert.Equal(
            ["ManagerUserId", "PartnerId"],
            SingleEvent<TaskUpdatedDomainEvent>(task.DomainEvents).ChangedFields);

        var contact = ContactTestData.ValidContact();
        contact.RecordUpdated(Now, ["ManagerUserId", "AssigneeUserId"]);
        Assert.Equal(
            ["ManagerUserId", "AssigneeUserId"],
            SingleEvent<ContactUpdatedDomainEvent>(contact.DomainEvents).ChangedFields);
    }
}
