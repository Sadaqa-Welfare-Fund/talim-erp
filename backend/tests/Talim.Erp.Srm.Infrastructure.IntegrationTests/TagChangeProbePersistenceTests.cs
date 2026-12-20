using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Enums;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The one collection the change probe does see: tag links. Their entries are separate from the aggregate's, so
/// the probe looks for <c>TagLink</c> rows the aggregate gained or lost and reports the navigation by name —
/// which is what lets a tag-only edit say "Tags" in the activity log instead of naming nothing. Loaded the way
/// the update handler loads it (<c>GetWithTagsAsync</c>), against real EF and Postgres.
/// </summary>
public sealed class TagChangeProbePersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 7, 27, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    private Guid _taskId;
    private Guid _siblingId;
    private Guid _held;
    private Guid _other;

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        var country = Country.Create($"Kenya-{Guid.NewGuid():N}", TestCatalogueCode.Next());
        var city = City.Create(country.Id, $"City-{Guid.NewGuid():N}");
        var partnerType = PartnerType.Create($"NGO-{Guid.NewGuid():N}");
        var taskType = TaskType.Create($"Call-{Guid.NewGuid():N}");
        var held = Tag.Create($"Follow-up-{Guid.NewGuid():N}");
        var other = Tag.Create($"Urgent-{Guid.NewGuid():N}");
        context.Countries.Add(country);
        context.Cities.Add(city);
        context.PartnerTypes.Add(partnerType);
        context.TaskTypes.Add(taskType);
        context.Tags.AddRange(held, other);
        await context.SaveChangesAsync();

        var partner = PartnerTestData.ValidPartner(country.Id, city.Id, partnerType.Id, $"Acme-{Guid.NewGuid():N}");
        context.Partners.Add(partner);
        await context.SaveChangesAsync();

        var task = TaskItem.Create(
            "Review partner application", Now.AddDays(1), Now, taskType.Id, Guid.NewGuid(),
            TaskItemPriority.High, partnerId: partner.Id);
        task.SetTags([held.Id]);
        var sibling = TaskItem.Create(
            "Call the partner", Now.AddDays(2), Now, taskType.Id, Guid.NewGuid(),
            TaskItemPriority.Low, partnerId: partner.Id);
        sibling.SetTags([held.Id]);
        context.Tasks.AddRange(task, sibling);
        await context.SaveChangesAsync();

        (_taskId, _siblingId, _held, _other) = (task.Id, sibling.Id, held.Id, other.Id);
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    private async Task<(TaskItem Task, AggregateChangeProbe Probe, SrmDbContext Context)> TrackedAsync()
    {
        var context = CreateContext();
        var task = await new TaskRepository(context).GetWithTagsAsync(_taskId, CancellationToken.None);
        return (task!, new AggregateChangeProbe(context), context);
    }

    [Fact]
    public async Task Adding_a_tag_alone_reports_Tags()
    {
        var (task, probe, context) = await TrackedAsync();
        await using var _ = context;

        task.SetTags([_held, _other]);

        Assert.Equal([nameof(TaskItem.Tags)], probe.ModifiedPropertyNames(task));
    }

    [Fact]
    public async Task Removing_a_tag_alone_reports_Tags()
    {
        var (task, probe, context) = await TrackedAsync();
        await using var _ = context;

        task.SetTags(null);

        Assert.Equal([nameof(TaskItem.Tags)], probe.ModifiedPropertyNames(task));
    }

    /// <summary>Re-sending the set the task already carries is not a change — the replacement diffs, so no link
    /// row is added or deleted and the probe has nothing to report.</summary>
    [Fact]
    public async Task Re_sending_the_held_set_reports_nothing()
    {
        var (task, probe, context) = await TrackedAsync();
        await using var _ = context;

        task.SetTags([_held]);

        Assert.Empty(probe.ModifiedPropertyNames(task));
    }

    [Fact]
    public async Task A_retitle_with_a_tag_change_reports_both()
    {
        var (task, probe, context) = await TrackedAsync();
        await using var _ = context;

        task.Update(
            "Renamed", task.Description, task.DueAt, task.Priority, task.TaskTypeId, task.AssigneeUserId, Now,
            task.PartnerId, task.CampaignId, task.ProjectId, task.ContactId);
        task.SetTags([_other]);

        var detected = probe.ModifiedPropertyNames(task);

        Assert.Contains(nameof(TaskItem.Title), detected);
        Assert.Contains(nameof(TaskItem.Tags), detected);
        Assert.Single(detected, nameof(TaskItem.Tags));
    }

    /// <summary>The links are matched to their owner by foreign key, so a tag edit on another task tracked in the
    /// same unit of work is not attributed to this one.</summary>
    [Fact]
    public async Task Another_tasks_tag_edit_is_not_reported()
    {
        var (task, probe, context) = await TrackedAsync();
        await using var _ = context;
        var sibling = await new TaskRepository(context).GetWithTagsAsync(_siblingId, CancellationToken.None);

        sibling!.SetTags([_held, _other]);

        Assert.Empty(probe.ModifiedPropertyNames(task));
    }
}
