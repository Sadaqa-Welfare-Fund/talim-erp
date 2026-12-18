using Talim.Erp.Notifications.Domain.Aggregates;
using Talim.Erp.Notifications.Infrastructure.IntegrationTests.Helpers;
using Talim.Erp.Notifications.Infrastructure.Repositories;

namespace Talim.Erp.Notifications.Infrastructure.IntegrationTests.Templates;

public class NotificationTemplateRepositoryIntegrationTests
{
    [Fact]
    public async Task GetByKeyAsync_ReturnsTemplate()
    {
        await using var database = await TestSqliteDatabase.CreateAsync();
        var repository = new NotificationTemplateRepository(database.Context);

        var template = NotificationTemplate.Create("welcome", "Subject", "Body", isHtml: true, nowUtc: DateTimeOffset.UtcNow);
        await repository.AddAsync(template, CancellationToken.None);
        // Repositories stage only; flush via the context (TransactionBehavior owns this in production).
        await database.Context.SaveChangesAsync(CancellationToken.None);

        var retrieved = await repository.GetByKeyAsync("welcome", CancellationToken.None);

        Assert.NotNull(retrieved);
        Assert.Equal(template.Id, retrieved!.Id);
        Assert.Equal("Subject", retrieved.SubjectTemplate);
    }

    [Fact]
    public async Task GetByKeyAsync_ReturnsNull_WhenMissing()
    {
        await using var database = await TestSqliteDatabase.CreateAsync();
        var repository = new NotificationTemplateRepository(database.Context);

        var result = await repository.GetByKeyAsync("does-not-exist", CancellationToken.None);

        Assert.Null(result);
    }
}


