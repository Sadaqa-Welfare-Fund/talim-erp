using Moq;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Domain.Campaigns.Aggregates;
using Talim.Erp.Srm.Domain.Campaigns.Events;
using Talim.Erp.Srm.Domain.Contacts.Aggregates;
using Talim.Erp.Srm.Domain.Contacts.Events;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Events;
using Talim.Erp.Srm.Domain.Projects.Aggregates;
using Talim.Erp.Srm.Domain.Projects.Events;
using Talim.Erp.Srm.Domain.Tasks.Aggregates;
using Talim.Erp.Srm.Domain.Tasks.Events;
using CampaignHandlers = Talim.Erp.Srm.Application.Features.Campaigns.Events;
using ContactHandlers = Talim.Erp.Srm.Application.Features.Contacts.Events;
using PartnerHandlers = Talim.Erp.Srm.Application.Features.Partners.Events;
using ProjectHandlers = Talim.Erp.Srm.Application.Features.Projects.Events;
using TaskHandlers = Talim.Erp.Srm.Application.Features.Tasks.Events;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// Each edit event appends exactly one row to its own aggregate's log, with the action the trail reads by and a
/// description that names the fields and never their values.
/// </summary>
public class UpdateActivityLogHandlerTests
{
    private static readonly DateTimeOffset Occurred = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly Guid _id = Guid.NewGuid();

    private static Mock<TRepository> Capturing<TRepository, TLog>(out Func<TLog?> written)
        where TRepository : class, Talim.Erp.SharedKernel.Repositories.IRepository<TLog>
        where TLog : class, Talim.Erp.SharedKernel.Common.IAggregateRoot
    {
        var repository = new Mock<TRepository>();
        TLog? captured = null;
        repository
            .Setup(r => r.AddAsync(It.IsAny<TLog>(), It.IsAny<CancellationToken>()))
            .Callback<TLog, CancellationToken>((log, _) => captured = log)
            .ReturnsAsync((TLog log, CancellationToken _) => log);
        written = () => captured;
        return repository;
    }

    [Fact]
    public async Task PartnerProfileUpdated_WritesOneProfileUpdatedRow()
    {
        var repository = Capturing<IPartnerActivityLogRepository, PartnerActivityLog>(out var written);

        await new PartnerHandlers.PartnerProfileUpdatedDomainEventHandler(repository.Object)
            .Handle(new PartnerProfileUpdatedDomainEvent(_id, ["Name", "Website"], Occurred), default);

        var row = written()!;
        Assert.Equal(_id, row.PartnerId);
        Assert.Equal("ProfileUpdated", row.Action);
        Assert.Equal("Partner profile updated (Name, Website).", row.Description);
        Assert.Equal(Occurred, row.OccurredOnUtc);
        repository.Verify(
            r => r.AddAsync(It.IsAny<PartnerActivityLog>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task PartnerComplianceUpdated_WritesOneComplianceUpdatedRow()
    {
        var repository = Capturing<IPartnerActivityLogRepository, PartnerActivityLog>(out var written);

        await new PartnerHandlers.PartnerComplianceUpdatedDomainEventHandler(repository.Object)
            .Handle(new PartnerComplianceUpdatedDomainEvent(_id, ["RiskLevel"], Occurred), default);

        var row = written()!;
        Assert.Equal("ComplianceUpdated", row.Action);
        Assert.Equal("Partner compliance updated (Risk Level).", row.Description);
    }

    /// <summary>An edit detection could not see reads as the bare sentence — the log has nothing further to
    /// say about it, and inventing a phrase for it would claim knowledge it does not have.</summary>
    [Fact]
    public async Task AnUndetectedEdit_ReadsAsTheBareSentence()
    {
        var repository = Capturing<IPartnerActivityLogRepository, PartnerActivityLog>(out var written);

        await new PartnerHandlers.PartnerProfileUpdatedDomainEventHandler(repository.Object)
            .Handle(new PartnerProfileUpdatedDomainEvent(_id, [], Occurred), default);

        Assert.Equal("Partner profile updated.", written()!.Description);
    }

    [Fact]
    public async Task ContactUpdated_WritesOneUpdatedRow()
    {
        var repository = Capturing<IContactActivityLogRepository, ContactActivityLog>(out var written);

        await new ContactHandlers.ContactUpdatedDomainEventHandler(repository.Object)
            .Handle(new ContactUpdatedDomainEvent(_id, ["JobTitle"], Occurred), default);

        var row = written()!;
        Assert.Equal(_id, row.ContactId);
        Assert.Equal("Updated", row.Action);
        Assert.Equal("Contact updated (Job Title).", row.Description);
    }

    [Fact]
    public async Task CampaignUpdated_WritesOneUpdatedRow()
    {
        var repository = Capturing<ICampaignActivityLogRepository, CampaignActivityLog>(out var written);

        await new CampaignHandlers.CampaignUpdatedDomainEventHandler(repository.Object)
            .Handle(new CampaignUpdatedDomainEvent(_id, ["Name"], Occurred), default);

        var row = written()!;
        Assert.Equal(_id, row.CampaignId);
        Assert.Equal("Updated", row.Action);
        Assert.Equal("Campaign updated (Name).", row.Description);
    }

    [Fact]
    public async Task ProjectUpdated_WritesOneUpdatedRow()
    {
        var repository = Capturing<IProjectActivityLogRepository, ProjectActivityLog>(out var written);

        await new ProjectHandlers.ProjectUpdatedDomainEventHandler(repository.Object)
            .Handle(new ProjectUpdatedDomainEvent(_id, ["Title", "BeneficiaryCount"], Occurred), default);

        var row = written()!;
        Assert.Equal(_id, row.ProjectId);
        Assert.Equal("Updated", row.Action);
        Assert.Equal("Project updated (Title, Beneficiary Count).", row.Description);
    }

    [Fact]
    public async Task TaskUpdated_WritesOneUpdatedRow()
    {
        var repository = Capturing<ITaskActivityLogRepository, TaskActivityLog>(out var written);

        await new TaskHandlers.TaskUpdatedDomainEventHandler(repository.Object)
            .Handle(new TaskUpdatedDomainEvent(_id, ["Title", "DueAt"], Occurred), default);

        var row = written()!;
        Assert.Equal(_id, row.TaskId);
        Assert.Equal("Updated", row.Action);
        Assert.Equal("Task updated (Title, Due At).", row.Description);
    }

    /// <summary>
    /// The guarantee the whole design rests on, asserted where it could be broken: an edit that moved the most
    /// sensitive data in the module leaves a row that discloses none of it. Nothing on the path from probe to
    /// description accepts a value, so this passes by construction — which is exactly why it is worth a test
    /// that would fail the moment somebody adds one.
    /// </summary>
    [Fact]
    public async Task NoFieldValueEverReachesTheDescription()
    {
        var repository = Capturing<IPartnerActivityLogRepository, PartnerActivityLog>(out var written);

        await new PartnerHandlers.PartnerProfileUpdatedDomainEventHandler(repository.Object)
            .Handle(
                new PartnerProfileUpdatedDomainEvent(
                    _id, ["BankAccounts", "Email", "Phone", "Address"], Occurred),
                default);

        var description = written()!.Description;

        Assert.Equal("Partner profile updated (Bank Accounts, Email, Phone, Address).", description);
        foreach (var value in new[] { "GB33BUKB", "hi@acme.org", "+61400000000", "1 George St" })
        {
            Assert.DoesNotContain(value, description, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>The list is capped so the log's own truncation can never cut it mid-word.</summary>
    [Fact]
    public async Task MoreThanFiveFields_NamesFiveAndCountsTheRest()
    {
        var repository = Capturing<IPartnerActivityLogRepository, PartnerActivityLog>(out var written);
        string[] fields = ["Name", "Website", "PartnerTypeId", "Email", "Phone", "Address", "Countries"];

        await new PartnerHandlers.PartnerProfileUpdatedDomainEventHandler(repository.Object)
            .Handle(new PartnerProfileUpdatedDomainEvent(_id, fields, Occurred), default);

        Assert.Equal(
            "Partner profile updated (Name, Website, Partner Type, Email, Phone +2 more).",
            written()!.Description);
        Assert.True(written()!.Description.Length < PartnerActivityLog.MaxDescriptionLength);
    }

    /// <summary>Field names read as words, derived from the identifier rather than mapped — so a field nobody
    /// has written yet still renders correctly.</summary>
    [Theory]
    [InlineData("Name", "Name")]
    [InlineData("PartnerTypeId", "Partner Type")]
    [InlineData("ManagerUserId", "Manager")]
    [InlineData("AddressLine1", "Address Line1")]
    [InlineData("Id", "Id")]
    public void FieldNamesAreDerivedFromTheIdentifier(string property, string expected)
    {
        Assert.Equal($"X ({expected}).", UpdateActivityDescription.Compose("X", [property]));
    }
}
