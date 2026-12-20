using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Domain.Contacts.Enums;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Infrastructure.Persistence;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The half of the guarantee the aggregate cannot give. `Contact.LinkToPartner` closes every path through the
/// application; these assert the database refuses the same states for a writer that never goes through it — an
/// import, a fix applied by hand, a service that does not exist yet.
/// <para>
/// They write raw SQL on purpose. Going through the aggregate would only re-prove what the domain tests already
/// prove, and the point here is that nothing else can misbehave either.
/// </para>
/// </summary>
public sealed class ContactPrimaryMarkerConstraintTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private Guid _foundation;
    private Guid _competitor;
    private Guid _kenya;
    private Guid _nairobi;
    private Guid _ngo;

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        var kenya = Country.Create("Freedonia", TestCatalogueCode.Next());
        var kenyaCity = City.Create(kenya.Id, $"City-{Guid.NewGuid():N}");
        var ngo = PartnerType.Create("NGO");
        context.Countries.Add(kenya);
        context.Cities.Add(kenyaCity);
        context.PartnerTypes.Add(ngo);
        await context.SaveChangesAsync();

        _nairobi = await ContactTestData.SeedCityAsync(context, kenya.Id, "Nairobi");

        var foundation = PartnerTestData.ValidPartner(kenya.Id, _nairobi, ngo.Id, "Foundation");
        var competitor = PartnerTestData.ValidPartner(kenya.Id, _nairobi, ngo.Id, "Competitor");
        context.Partners.AddRange(foundation, competitor);
        await context.SaveChangesAsync();

        (_foundation, _competitor, _kenya, _ngo) = (foundation.Id, competitor.Id, kenya.Id, ngo.Id);
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    private async Task<Guid> SeedContactAsync(Guid? partnerId, bool markPrimary)
    {
        await using var context = CreateContext();
        var contact = ContactAggregate.Create(
            $"C{Guid.NewGuid():N}"[..12], Now,
            EmailAddress.Create($"{Guid.NewGuid():N}@acme.org"),
            PhoneNumber.Create("+254700000000"));
        contact.SetLocation(_kenya, _nairobi);
        contact.SetContactType(ContactType.Primary);

        if (partnerId is { } id)
        {
            contact.LinkToPartner(id, Now);
            if (markPrimary)
            {
                contact.MarkPrimaryFor(id, Now);
            }
        }

        context.Contacts.Add(contact);
        await context.SaveChangesAsync();
        return contact.Id;
    }

    private async Task<Exception?> RunSqlAsync(string sql)
    {
        await using var context = CreateContext();
        try
        {
            await context.Database.ExecuteSqlRawAsync(sql);
            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    // 6.3 — the state the whole change exists to make unwritable, attempted from outside the aggregate.
    [Fact]
    public async Task UnlinkingAPrimaryContactByHand_IsRefused()
    {
        var contactId = await SeedContactAsync(_foundation, markPrimary: true);

        var error = await RunSqlAsync(
            $"""UPDATE "Contacts" SET "PartnerId" = NULL WHERE "Id" = '{contactId}';""");

        Assert.NotNull(error);
    }

    [Fact]
    public async Task MovingAPrimaryContactByHand_IsRefused()
    {
        var contactId = await SeedContactAsync(_foundation, markPrimary: true);

        var error = await RunSqlAsync(
            $"""UPDATE "Contacts" SET "PartnerId" = '{_competitor}' WHERE "Id" = '{contactId}';""");

        Assert.NotNull(error);
    }

    [Fact]
    public async Task MarkingAContactForAPartnerItIsNotLinkedTo_IsRefused()
    {
        var contactId = await SeedContactAsync(_foundation, markPrimary: false);

        var error = await RunSqlAsync(
            $"""UPDATE "Contacts" SET "PrimaryForPartnerId" = '{_competitor}' WHERE "Id" = '{contactId}';""");

        Assert.NotNull(error);
    }

    // 6.4 — one primary per partner, enforced by the database rather than by the handler alone.
    [Fact]
    public async Task ASecondPrimaryForTheSamePartner_IsRefused()
    {
        await SeedContactAsync(_foundation, markPrimary: true);
        var second = await SeedContactAsync(_foundation, markPrimary: false);

        var error = await RunSqlAsync(
            $"""UPDATE "Contacts" SET "PrimaryForPartnerId" = '{_foundation}' WHERE "Id" = '{second}';""");

        Assert.NotNull(error);
    }

    // 6.5 — the null-tolerance the uniqueness relies on. Without it every unmarked contact would collide.
    [Fact]
    public async Task ManyUnmarkedAndUnlinkedContacts_DoNotCollide()
    {
        await SeedContactAsync(_foundation, markPrimary: false);
        await SeedContactAsync(_foundation, markPrimary: false);
        await SeedContactAsync(null, markPrimary: false);
        await SeedContactAsync(null, markPrimary: false);

        await using var context = CreateContext();
        Assert.True(await context.Contacts.CountAsync() >= 4);
    }

    // The rule reads the state a transaction leaves behind, not the states it passes through — which is why it
    // is deferred, and what makes the two cases below legal.
    [Fact]
    public async Task MovingTheMarkerBetweenTwoContactsInOneTransaction_Commits()
    {
        var current = await SeedContactAsync(_foundation, markPrimary: true);
        var next = await SeedContactAsync(_foundation, markPrimary: false);

        var error = await RunSqlAsync($"""
            BEGIN;
            UPDATE "Contacts" SET "PrimaryForPartnerId" = '{_foundation}' WHERE "Id" = '{next}';
            UPDATE "Contacts" SET "PrimaryForPartnerId" = NULL WHERE "Id" = '{current}';
            COMMIT;
            """);

        Assert.Null(error);
    }

    [Fact]
    public async Task ClearingBothColumnsInOneTransaction_Commits()
    {
        var contactId = await SeedContactAsync(_foundation, markPrimary: true);

        var error = await RunSqlAsync($"""
            BEGIN;
            UPDATE "Contacts" SET "PartnerId" = NULL WHERE "Id" = '{contactId}';
            UPDATE "Contacts" SET "PrimaryForPartnerId" = NULL WHERE "Id" = '{contactId}';
            COMMIT;
            """);

        Assert.Null(error);
    }

    // 4.5 — the partner delete, proved by raw SQL because no endpoint does it and the schema has to be right
    // before one arrives. Two referential actions fire in an order Postgres does not promise; only a deferred
    // rule lets both clear their column before anything is judged.
    [Fact]
    public async Task DeletingAPartnerThatHasAPrimaryContact_Succeeds()
    {
        await using var setup = CreateContext();
        var doomed = PartnerTestData.ValidPartner(_kenya, _nairobi, _ngo, "Doomed");
        setup.Partners.Add(doomed);
        await setup.SaveChangesAsync();

        var contactId = await SeedContactAsync(doomed.Id, markPrimary: true);

        var error = await RunSqlAsync($"""DELETE FROM "Partners" WHERE "Id" = '{doomed.Id}';""");

        Assert.Null(error);

        await using var context = CreateContext();
        var contact = await context.Contacts.SingleAsync(c => c.Id == contactId);
        Assert.Null(contact.PartnerId);
        Assert.Null(contact.PrimaryForPartnerId);
    }

    // 4.3 — the rules exist in the database, not merely in the migration file. EF knows about neither, so
    // nothing else would notice if the raw SQL silently did not run.
    [Fact]
    public async Task BothDatabaseRulesArePresent()
    {
        await using var context = CreateContext();
        var connection = (NpgsqlConnection)context.Database.GetDbConnection();
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT
              (SELECT count(*) FROM pg_trigger
                 WHERE tgname = 'CK_Contacts_PrimaryMarkerMatchesLink' AND tgdeferrable)
            + (SELECT count(*) FROM pg_constraint
                 WHERE conname = 'UQ_Contacts_PrimaryForPartnerId' AND condeferrable);
            """;

        Assert.Equal(2L, Convert.ToInt64(await command.ExecuteScalarAsync()));
    }
}
