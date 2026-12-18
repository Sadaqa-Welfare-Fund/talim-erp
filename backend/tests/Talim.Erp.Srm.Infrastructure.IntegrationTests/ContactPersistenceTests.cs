using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Contacts.Enums;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Proves the Contact mapping against real Postgres: the round-trip, the SmartEnums stored by name, the value
/// objects rebuilt through their factories, the jsonb collections, the ContactLanguages join table and the
/// foreign keys behind every reference.
/// </summary>
public sealed class ContactPersistenceTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    [Fact]
    public async Task Contact_RoundTripsWhole()
    {
        Guid contactId;
        Guid countryId;
        Guid cityId;
        Guid languageId;

        await using (var context = CreateContext())
        {
            countryId = await ContactTestData.SeedCountryAsync(context, $"Kenya-{Guid.NewGuid():N}");
            cityId = await ContactTestData.SeedCityAsync(context, countryId, $"Nairobi-{Guid.NewGuid():N}");
            languageId = await ContactTestData.SeedLanguageAsync(context, $"Swahili-{Guid.NewGuid():N}");

            var contact = ContactTestData.ValidContact(countryId, cityId, "Amina Yusuf", ContactType.Finance);
            contact.SetJobTitle("Programme Director");
            contact.SetChannels(
                ContactTestData.ValidEmail(),
                ContactTestData.ValidPhone(),
                ContactTestData.ValidWhatsapp(),
                PhoneNumber.Create("+254799999999"),
                ContactChannel.WhatsApp);
            contact.SetLanguages([languageId]);
            contact.SetAdditionalEmails([EmailAddress.Create("ops@acme.org")]);
            contact.SetAdditionalPhones([PhoneNumber.Create("+254722222222")]);

            context.Contacts.Add(contact);
            await context.SaveChangesAsync();
            contactId = contact.Id;
        }

        await using (var context = CreateContext())
        {
            var repository = new ContactRepository(context);
            var read = await repository.GetWithReferencesAsync(contactId, CancellationToken.None);

            Assert.NotNull(read);
            Assert.Equal("Amina Yusuf", read!.Name);
            Assert.Equal("Programme Director", read.JobTitle);
            // The city became a reference: the round-trip is on the id, not a free-text name.
            Assert.Equal(cityId, read.CityId);
            Assert.Equal(countryId, read.CountryId);

            // Value objects rebuilt through their factories.
            Assert.Equal("amina@acme.org", read.Email.Value);
            Assert.Equal("+254700000000", read.Phone.Value);
            Assert.Equal("+254711111111", read.Whatsapp!.Value);
            Assert.Equal("+254799999999", read.EmergencyContact!.Value);

            // SmartEnums by name.
            Assert.Equal(ContactChannel.WhatsApp, read.PreferredChannel);
            Assert.Equal(ContactType.Finance, read.ContactType);
            // Activeness is a boolean column; a contact is born active.
            Assert.True(read.IsActive);

            Assert.Equal(languageId, Assert.Single(read.LanguageIds));

            // jsonb collections.
            Assert.Equal("ops@acme.org", Assert.Single(read.AdditionalEmails).Value);
            Assert.Equal("+254722222222", Assert.Single(read.AdditionalPhones).Value);
        }
    }

    // The one test that proves the migration, the configuration and the model agree: a contact with no country
    // and no city — MinimalContact's whole point — must actually persist and read back with both null, not
    // merely compile against a nullable property.
    [Fact]
    public async Task Contact_WithNoLocationAtAll_RoundTripsNull()
    {
        Guid contactId;
        await using (var context = CreateContext())
        {
            var contact = ContactTestData.MinimalContact();
            context.Contacts.Add(contact);
            await context.SaveChangesAsync();
            contactId = contact.Id;
        }

        await using (var context = CreateContext())
        {
            var read = await context.Contacts.SingleAsync(c => c.Id == contactId);

            Assert.Null(read.CountryId);
            Assert.Null(read.CityId);
        }
    }

    [Fact]
    public async Task SmartEnums_StoredByName_NotOrdinal()
    {
        Guid contactId;
        await using (var context = CreateContext())
        {
            var countryId = await ContactTestData.SeedCountryAsync(context, $"C-{Guid.NewGuid():N}");
            var cityId = await ContactTestData.SeedCityAsync(context, countryId, $"City-{Guid.NewGuid():N}");
            var contact = ContactTestData.ValidContact(countryId, cityId, "ByName", ContactType.Emergency);
            context.Contacts.Add(contact);
            await context.SaveChangesAsync();
            contactId = contact.Id;
        }

        await using (var context = CreateContext())
        {
            // Read the raw columns: a reordered enum must not be able to reinterpret stored rows.
            var stored = await context.Database
                .SqlQuery<string>($"SELECT \"ContactType\" AS \"Value\" FROM \"Contacts\" WHERE \"Id\" = {contactId}")
                .SingleAsync();

            Assert.Equal("Emergency", stored);
        }
    }

    [Fact]
    public async Task NoAdditionalChannels_ReadBackEmpty_NotNull()
    {
        Guid contactId;
        await using (var context = CreateContext())
        {
            var countryId = await ContactTestData.SeedCountryAsync(context, $"C-{Guid.NewGuid():N}");
            var cityId = await ContactTestData.SeedCityAsync(context, countryId, $"City-{Guid.NewGuid():N}");
            var contact = ContactTestData.ValidContact(countryId, cityId, "Bare");
            context.Contacts.Add(contact);
            await context.SaveChangesAsync();
            contactId = contact.Id;
        }

        await using (var context = CreateContext())
        {
            var read = await context.Contacts.SingleAsync(c => c.Id == contactId);

            Assert.Empty(read.AdditionalEmails);
            Assert.Empty(read.AdditionalPhones);
        }
    }

    [Fact]
    public async Task LanguageLinks_OneRowPerReference()
    {
        Guid contactId;
        await using (var context = CreateContext())
        {
            var countryId = await ContactTestData.SeedCountryAsync(context, $"C-{Guid.NewGuid():N}");
            var cityId = await ContactTestData.SeedCityAsync(context, countryId, $"City-{Guid.NewGuid():N}");
            var a = await ContactTestData.SeedLanguageAsync(context, $"L1-{Guid.NewGuid():N}");
            var b = await ContactTestData.SeedLanguageAsync(context, $"L2-{Guid.NewGuid():N}");
            var c = await ContactTestData.SeedLanguageAsync(context, $"L3-{Guid.NewGuid():N}");

            var contact = ContactTestData.ValidContact(countryId, cityId, "Polyglot");
            contact.SetLanguages([a, b, c]);
            context.Contacts.Add(contact);
            await context.SaveChangesAsync();
            contactId = contact.Id;
        }

        await using (var context = CreateContext())
        {
            var rows = await context.Database
                .SqlQuery<int>($"SELECT COUNT(*)::int AS \"Value\" FROM \"ContactLanguages\" WHERE \"ContactId\" = {contactId}")
                .SingleAsync();

            Assert.Equal(3, rows);
        }
    }

    [Fact]
    public async Task UnknownCountryId_RejectedByForeignKey()
    {
        await using var context = CreateContext();
        // The city is real so the only dangling reference — and the only FK that can refuse — is the country.
        var countryId = await ContactTestData.SeedCountryAsync(context, $"C-{Guid.NewGuid():N}");
        var cityId = await ContactTestData.SeedCityAsync(context, countryId, $"City-{Guid.NewGuid():N}");
        var contact = ContactTestData.ValidContact(Guid.NewGuid(), cityId, "Dangling");
        context.Contacts.Add(contact);

        // No catalogue row matches: the database refuses rather than storing a dangling reference.
        await Assert.ThrowsAnyAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task UnknownLanguageId_RejectedByForeignKey()
    {
        await using var context = CreateContext();
        var countryId = await ContactTestData.SeedCountryAsync(context, $"C-{Guid.NewGuid():N}");
        var cityId = await ContactTestData.SeedCityAsync(context, countryId, $"City-{Guid.NewGuid():N}");

        var contact = ContactTestData.ValidContact(countryId, cityId, "DanglingLanguage");
        contact.SetLanguages([Guid.NewGuid()]);
        context.Contacts.Add(contact);

        await Assert.ThrowsAnyAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task ReferencedCountry_CannotBeDeleted()
    {
        Guid countryId;
        await using (var context = CreateContext())
        {
            countryId = await ContactTestData.SeedCountryAsync(context, $"C-{Guid.NewGuid():N}");
            var cityId = await ContactTestData.SeedCityAsync(context, countryId, $"City-{Guid.NewGuid():N}");
            context.Contacts.Add(ContactTestData.ValidContact(countryId, cityId, "Holder"));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var country = await context.Countries.SingleAsync(c => c.Id == countryId);
            context.Countries.Remove(country);

            // Restrict: a country in use cannot be removed out from under a contact.
            await Assert.ThrowsAnyAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task DeletingPartner_OrphansItsContacts_RatherThanDeletingThem()
    {
        Guid contactId;
        Guid partnerId;

        await using (var context = CreateContext())
        {
            var countryId = await ContactTestData.SeedCountryAsync(context, $"C-{Guid.NewGuid():N}");
            var cityId = await ContactTestData.SeedCityAsync(context, countryId, $"City-{Guid.NewGuid():N}");

            var partnerType = Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates.PartnerType.Create(
                $"NGO-{Guid.NewGuid():N}");
            context.PartnerTypes.Add(partnerType);
            await context.SaveChangesAsync();

            var partner = PartnerTestData.ValidPartner(countryId, cityId, partnerType.Id, $"P-{Guid.NewGuid():N}");
            context.Partners.Add(partner);
            await context.SaveChangesAsync();
            partnerId = partner.Id;

            var contact = ContactTestData.ValidContact(countryId, cityId, "Linked");
            contact.LinkToPartner(partnerId, DateTimeOffset.UtcNow);
            context.Contacts.Add(contact);
            await context.SaveChangesAsync();
            contactId = contact.Id;
        }

        await using (var context = CreateContext())
        {
            var partner = await context.Partners.SingleAsync(p => p.Id == partnerId);
            context.Partners.Remove(partner);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            // SET NULL, not cascade: a contact is a person, and losing the partner does not unmake them.
            var contact = await context.Contacts.SingleOrDefaultAsync(c => c.Id == contactId);

            Assert.NotNull(contact);
            Assert.Null(contact!.PartnerId);
        }
    }

    [Fact]
    public async Task DeletingContact_RemovesItsLinkRows()
    {
        Guid contactId;
        await using (var context = CreateContext())
        {
            var countryId = await ContactTestData.SeedCountryAsync(context, $"C-{Guid.NewGuid():N}");
            var cityId = await ContactTestData.SeedCityAsync(context, countryId, $"City-{Guid.NewGuid():N}");
            var languageId = await ContactTestData.SeedLanguageAsync(context, $"L-{Guid.NewGuid():N}");

            var contact = ContactTestData.ValidContact(countryId, cityId, "Doomed");
            contact.SetLanguages([languageId]);
            context.Contacts.Add(contact);
            await context.SaveChangesAsync();
            contactId = contact.Id;
        }

        await using (var context = CreateContext())
        {
            var contact = await context.Contacts.SingleAsync(c => c.Id == contactId);
            context.Contacts.Remove(contact);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var rows = await context.Database
                .SqlQuery<int>($"SELECT COUNT(*)::int AS \"Value\" FROM \"ContactLanguages\" WHERE \"ContactId\" = {contactId}")
                .SingleAsync();

            // Cascade: the links are part of the aggregate, not independent records.
            Assert.Equal(0, rows);
        }
    }
}
