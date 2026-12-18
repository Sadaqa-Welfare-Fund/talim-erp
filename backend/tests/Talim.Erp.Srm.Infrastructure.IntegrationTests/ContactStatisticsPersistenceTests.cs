using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Contacts.Enums;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// The contact statistics against real Postgres: the seven scalars, the three partitions and the language tally.
/// The module has no status, so what is asserted here is that a directory entity's boolean and its nullable
/// references produce sound numbers — partitions that sum, a tally that does not, and a deactivated contact still
/// inside `total`.
/// </summary>
public sealed class ContactStatisticsPersistenceTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    private Guid _kenya;
    private Guid _nairobi;
    private Guid _australia;
    private Guid _sydney;
    private Guid _swahili;
    private Guid _arabic;
    private Guid _partner;

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        _kenya = await ContactTestData.SeedCountryAsync(context, "Freedonia");
        _nairobi = await ContactTestData.SeedCityAsync(context, _kenya, "Nairobi");
        _australia = await ContactTestData.SeedCountryAsync(context, "Genovia");
        _sydney = await ContactTestData.SeedCityAsync(context, _australia, "Sydney");
        _swahili = await ContactTestData.SeedLanguageAsync(context, "Dothraki");
        _arabic = await ContactTestData.SeedLanguageAsync(context, "Klingon");

        var type = PartnerType.Create("NGO");
        context.PartnerTypes.Add(type);
        await context.SaveChangesAsync();

        var partner = PartnerTestData.ValidPartner(_kenya, _nairobi, type.Id, "Acme Relief");
        context.Partners.Add(partner);
        await context.SaveChangesAsync();
        _partner = partner.Id;
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    [Fact]
    public async Task An_empty_module_reports_zeros_rather_than_failing()
    {
        // The scalars come from a group on a constant, which yields no row at all on an empty table. A fresh
        // environment is exactly where that would first be seen, so it gets its own test.
        await using var context = CreateContext();
        var counts = await new ContactRepository(context).GetStatisticsAsync(CancellationToken.None);

        Assert.Equal(0, counts.Total);
        Assert.Equal(0, counts.Active);
        Assert.Equal(0, counts.LinkedToPartner);
        Assert.Equal(0, counts.PrimaryForPartner);
        Assert.Equal(0, counts.WhatsappReachable);
        Assert.Equal(0, counts.EmergencyContactOnFile);
        Assert.Equal(0, counts.ContactTypeUnspecified);
        Assert.Equal(0, counts.PreferredChannelUnspecified);
        Assert.Empty(counts.ByContactType);
        Assert.Empty(counts.ByCountry);
        Assert.Empty(counts.WithLanguage);
    }

    [Fact]
    public async Task Partitions_sum_to_the_total_and_the_tally_does_not()
    {
        await SeedAsync();

        await using var context = CreateContext();
        var counts = await new ContactRepository(context).GetStatisticsAsync(CancellationToken.None);

        Assert.Equal(4, counts.Total);
        Assert.Equal(counts.Total, counts.ByContactType.Values.Sum());
        Assert.Equal(counts.Total, counts.ByPreferredChannel.Values.Sum());
        // Country is a partition here — one per contact — where the partner statistics tally it.
        Assert.Equal(counts.Total, counts.ByCountry.Values.Sum());

        // Three language links across two contacts, two contacts with none: the tally lands below the total and
        // is deliberately not equal to it.
        Assert.Equal(3, counts.WithLanguage.Values.Sum());
        Assert.NotEqual(counts.Total, counts.WithLanguage.Values.Sum());
    }

    [Fact]
    public async Task A_deactivated_contact_stays_in_the_total()
    {
        await SeedAsync();

        await using var context = CreateContext();
        var counts = await new ContactRepository(context).GetStatisticsAsync(CancellationToken.None);

        // Activity is a boolean, not a lifecycle: the contact is still in the directory and still in every
        // partition, it is just not active.
        Assert.Equal(4, counts.Total);
        Assert.Equal(3, counts.Active);
        Assert.Equal(counts.Total, counts.ByContactType.Values.Sum());
    }

    [Fact]
    public async Task The_linkage_and_reachability_scalars_count_what_they_say()
    {
        await SeedAsync();

        await using var context = CreateContext();
        var counts = await new ContactRepository(context).GetStatisticsAsync(CancellationToken.None);

        Assert.Equal(2, counts.LinkedToPartner);
        // Counts contacts marked primary — not partners. They coincide here because the write path keeps the
        // marker unique, which is an application invariant rather than a database one.
        Assert.Equal(1, counts.PrimaryForPartner);
        Assert.Equal(1, counts.WhatsappReachable);
        Assert.Equal(1, counts.EmergencyContactOnFile);
    }

    [Fact]
    public async Task The_axes_carry_the_values_in_use()
    {
        await SeedAsync();

        await using var context = CreateContext();
        var counts = await new ContactRepository(context).GetStatisticsAsync(CancellationToken.None);

        Assert.Equal(2, counts.ByContactType[ContactType.Primary]);
        Assert.Equal(1, counts.ByContactType[ContactType.Finance]);
        Assert.Equal(1, counts.ByContactType[ContactType.Technical]);
        Assert.False(counts.ByContactType.ContainsKey(ContactType.Emergency));

        // Standalone and Retired never call SetChannels themselves, so they carry the fixture's default —
        // Email, the same channel every pre-optional contact used to get.
        Assert.Equal(2, counts.ByPreferredChannel[ContactChannel.Email]);
        Assert.Equal(1, counts.ByPreferredChannel[ContactChannel.Phone]);
        Assert.Equal(1, counts.ByPreferredChannel[ContactChannel.WhatsApp]);

        Assert.Equal(3, counts.ByCountry[_kenya]);
        Assert.Equal(1, counts.ByCountry[_australia]);

        Assert.Equal(2, counts.WithLanguage[_swahili]);
        Assert.Equal(1, counts.WithLanguage[_arabic]);
    }

    [Fact]
    public async Task A_contact_with_no_type_or_channel_lands_in_the_unspecified_bucket()
    {
        // The whole reason this task adds MinimalContact: every other fixture in this file fills both fields
        // in, so without this case nothing in the suite ever writes a real null and the two Unspecified
        // scalars would stay at zero whatever the production code did.
        await using (var context = CreateContext())
        {
            var minimal = ContactTestData.MinimalContact(_kenya, _nairobi, "No Preferences");
            context.Contacts.Add(minimal);
            await context.SaveChangesAsync();
        }

        await using var readContext = CreateContext();
        var counts = await new ContactRepository(readContext).GetStatisticsAsync(CancellationToken.None);

        Assert.Equal(1, counts.Total);
        Assert.Equal(1, counts.ContactTypeUnspecified);
        Assert.Equal(1, counts.PreferredChannelUnspecified);
        Assert.Empty(counts.ByContactType);
        Assert.Empty(counts.ByPreferredChannel);
    }

    [Fact]
    public async Task A_contact_with_no_country_lands_in_the_country_unspecified_bucket()
    {
        // The located MinimalContact overload proves the located path in the test above; this one uses the
        // location-less overload so a real null country reaches the database and CountryUnspecified, which
        // no other test in this file exercises.
        await using (var context = CreateContext())
        {
            var minimal = ContactTestData.MinimalContact("No Country");
            context.Contacts.Add(minimal);
            await context.SaveChangesAsync();
        }

        await using var readContext = CreateContext();
        var counts = await new ContactRepository(readContext).GetStatisticsAsync(CancellationToken.None);

        Assert.Equal(1, counts.Total);
        Assert.Equal(1, counts.CountryUnspecified);
        // The contact with no country is excluded from the partition rather than keyed under a null/empty
        // guid — `ByCountry` stays empty, and its key type (non-nullable Guid) rules out a null key by
        // construction.
        Assert.Empty(counts.ByCountry);
    }

    [Fact]
    public async Task A_deleted_contact_counts_nowhere()
    {
        await SeedAsync();

        await using (var context = CreateContext())
        {
            var doomed = await context.Contacts.SingleAsync(c => c.Name == "Standalone");
            context.Contacts.Remove(doomed);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var counts = await new ContactRepository(context).GetStatisticsAsync(CancellationToken.None);

            // Contact is audited rather than soft-deletable, so the row is gone and no filter is involved.
            Assert.Equal(3, counts.Total);
            Assert.Equal(counts.Total, counts.ByCountry.Values.Sum());
        }
    }

    /// <summary>
    /// Four contacts, chosen so every relationship under test is observable:
    /// <list type="bullet">
    /// <item><description><b>Primary Linked</b> — Primary, Kenya, linked to the partner and marked its primary,
    /// speaks Swahili and Arabic, WhatsApp preferred and reachable.</description></item>
    /// <item><description><b>Finance Linked</b> — Finance, Kenya, linked to the partner, speaks Swahili, has an
    /// emergency contact.</description></item>
    /// <item><description><b>Standalone</b> — Primary, Australia, no partner, no languages.</description></item>
    /// <item><description><b>Retired</b> — Technical, Kenya, deactivated, no partner, no languages.</description></item>
    /// </list>
    /// </summary>
    private async Task SeedAsync()
    {
        await using var context = CreateContext();

        var primary = ContactTestData.ValidContact(_kenya, _nairobi, "Primary Linked");
        primary.SetChannels(
            ContactTestData.ValidEmail(),
            ContactTestData.ValidPhone(),
            ContactTestData.ValidWhatsapp(),
            null,
            ContactChannel.WhatsApp);
        primary.SetLanguages([_swahili]);
        primary.LinkToPartner(_partner, ContactTestData.Now);
        primary.MarkPrimaryFor(_partner, ContactTestData.Now);

        var finance = ContactTestData.ValidContact(_kenya, _nairobi, "Finance Linked", ContactType.Finance);
        finance.SetChannels(
            ContactTestData.ValidEmail(),
            ContactTestData.ValidPhone(),
            null,
            ContactTestData.ValidPhone(),
            ContactChannel.Phone);
        finance.SetLanguages([_swahili, _arabic]);
        finance.LinkToPartner(_partner, ContactTestData.Now);

        var standalone = ContactTestData.ValidContact(_australia, _sydney, "Standalone");

        var retired = ContactTestData.ValidContact(_kenya, _nairobi, "Retired", ContactType.Technical, isActive: false);

        context.Contacts.AddRange(primary, finance, standalone, retired);
        await context.SaveChangesAsync();
    }
}
