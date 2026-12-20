using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Domain.Contacts.Enums;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// Proves the full-replace write through real Postgres — the trap that erases data in silence.
/// <para>
/// A contact loaded by primary key alone presents an empty language set, because that load resolves to
/// <c>FindAsync</c> and never touches a navigation. <c>SetLanguages</c> then clears against that emptiness and
/// every language the contact had is gone, with no error anywhere: the row simply reads as a contact who
/// speaks nothing. These tests pin that a write built on <c>GetWithReferencesAsync</c> replaces against what
/// is stored, and that an update touching no languages leaves them intact.
/// </para>
/// </summary>
public sealed class ContactUpdatePersistenceTests : IAsyncLifetime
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

    /// <summary>`EfRepository.SaveChangesAsync` is a no-op — it only stages; `TransactionBehavior` owns the real
    /// save. A test that skips this asserts on nothing.</summary>
    private static Task SaveAsync(SrmDbContext context) => context.SaveChangesAsync();

    [Fact]
    public async Task FullReplace_ReplacesAgainstStoredState()
    {
        Guid contactId;
        Guid kept;
        Guid dropped;
        Guid added;

        await using (var context = CreateContext())
        {
            var countryId = await ContactTestData.SeedCountryAsync(context, $"C-{Guid.NewGuid():N}");
            var cityId = await ContactTestData.SeedCityAsync(context, countryId, $"City-{Guid.NewGuid():N}");
            kept = await ContactTestData.SeedLanguageAsync(context, $"Kept-{Guid.NewGuid():N}");
            dropped = await ContactTestData.SeedLanguageAsync(context, $"Dropped-{Guid.NewGuid():N}");
            added = await ContactTestData.SeedLanguageAsync(context, $"Added-{Guid.NewGuid():N}");

            var contact = ContactTestData.ValidContact(countryId, cityId, "Replacer");
            context.Contacts.Add(contact);
            await context.SaveChangesAsync();
            contactId = contact.Id;
        }

        await using (var context = CreateContext())
        {
            var repository = new ContactRepository(context);
            var contact = await repository.GetWithReferencesAsync(contactId, CancellationToken.None);

            // Replacing against loaded state: no duplicate key on the one that stays, and the dropped row goes.
            contact!.SetLanguages([kept, added]);
            await repository.UpdateAsync(contact, CancellationToken.None);
            await SaveAsync(context);
        }

        await using (var context = CreateContext())
        {
            var repository = new ContactRepository(context);
            var read = await repository.GetWithReferencesAsync(contactId, CancellationToken.None);

            Assert.Equal(2, read!.LanguageIds.Count);
            Assert.Contains(kept, read.LanguageIds);
            Assert.Contains(added, read.LanguageIds);
            Assert.DoesNotContain(dropped, read.LanguageIds);
        }
    }

    [Fact]
    public async Task UpdateTouchingNoLanguages_DoesNotEraseThem()
    {
        Guid contactId;
        Guid languageId;

        await using (var context = CreateContext())
        {
            var countryId = await ContactTestData.SeedCountryAsync(context, $"C-{Guid.NewGuid():N}");
            var cityId = await ContactTestData.SeedCityAsync(context, countryId, $"City-{Guid.NewGuid():N}");
            languageId = await ContactTestData.SeedLanguageAsync(context, $"L-{Guid.NewGuid():N}");

            var contact = ContactTestData.ValidContact(countryId, cityId, "Untouched");
            contact.SetLanguages([languageId]);
            context.Contacts.Add(contact);
            await context.SaveChangesAsync();
            contactId = contact.Id;
        }

        await using (var context = CreateContext())
        {
            var repository = new ContactRepository(context);
            var contact = await repository.GetWithReferencesAsync(contactId, CancellationToken.None);

            // A job-title edit. The references must survive a write that never mentions them.
            contact!.SetJobTitle("Regional Lead");
            await repository.UpdateAsync(contact, CancellationToken.None);
            await SaveAsync(context);
        }

        await using (var context = CreateContext())
        {
            var repository = new ContactRepository(context);
            var read = await repository.GetWithReferencesAsync(contactId, CancellationToken.None);

            Assert.Equal("Regional Lead", read!.JobTitle);
            Assert.Equal(languageId, Assert.Single(read.LanguageIds));
        }
    }

    [Fact]
    public async Task LoadByIdAlone_DoesNotCarryLanguages()
    {
        // The trap itself, pinned as behaviour rather than as folklore: GetByIdAsync resolves to FindAsync and
        // never loads a navigation. This is why GetWithReferencesAsync exists and why it is not an override —
        // a write built on this load would clear the languages against an empty set and lose them silently.
        Guid contactId;
        await using (var context = CreateContext())
        {
            var countryId = await ContactTestData.SeedCountryAsync(context, $"C-{Guid.NewGuid():N}");
            var cityId = await ContactTestData.SeedCityAsync(context, countryId, $"City-{Guid.NewGuid():N}");
            var languageId = await ContactTestData.SeedLanguageAsync(context, $"L-{Guid.NewGuid():N}");

            var contact = ContactTestData.ValidContact(countryId, cityId, "Trap");
            contact.SetLanguages([languageId]);
            context.Contacts.Add(contact);
            await context.SaveChangesAsync();
            contactId = contact.Id;
        }

        // A context each: within one, the two loads resolve to the same tracked instance, so the second would
        // populate the first's collection and hide exactly what this test is about.
        await using (var context = CreateContext())
        {
            var byId = await new ContactRepository(context).GetByIdAsync(contactId, CancellationToken.None);
            Assert.Empty(byId!.LanguageIds);
        }

        await using (var context = CreateContext())
        {
            var withRefs = await new ContactRepository(context)
                .GetWithReferencesAsync(contactId, CancellationToken.None);
            Assert.Single(withRefs!.LanguageIds);
        }
    }

    [Fact]
    public async Task ReplacingJsonbCollections_IsDetectedAndPersisted()
    {
        Guid contactId;
        await using (var context = CreateContext())
        {
            var countryId = await ContactTestData.SeedCountryAsync(context, $"C-{Guid.NewGuid():N}");
            var cityId = await ContactTestData.SeedCityAsync(context, countryId, $"City-{Guid.NewGuid():N}");
            var contact = ContactTestData.ValidContact(countryId, cityId, "Jsonb");
            contact.SetAdditionalEmails([EmailAddress.Create("old@acme.org")]);
            context.Contacts.Add(contact);
            await context.SaveChangesAsync();
            contactId = contact.Id;
        }

        await using (var context = CreateContext())
        {
            var repository = new ContactRepository(context);
            var contact = await repository.GetWithReferencesAsync(contactId, CancellationToken.None);

            // Without the value comparer the replaced list would read as unchanged and never persist.
            contact!.SetAdditionalEmails([EmailAddress.Create("new@acme.org")]);
            await repository.UpdateAsync(contact, CancellationToken.None);
            await SaveAsync(context);
        }

        await using (var context = CreateContext())
        {
            var read = await context.Contacts.SingleAsync(c => c.Id == contactId);

            Assert.Equal("new@acme.org", Assert.Single(read.AdditionalEmails).Value);
        }
    }

    [Fact]
    public async Task StatusTransition_Persists()
    {
        Guid contactId;
        await using (var context = CreateContext())
        {
            var countryId = await ContactTestData.SeedCountryAsync(context, $"C-{Guid.NewGuid():N}");
            var cityId = await ContactTestData.SeedCityAsync(context, countryId, $"City-{Guid.NewGuid():N}");
            var contact = ContactTestData.ValidContact(countryId, cityId, "Transitions");
            context.Contacts.Add(contact);
            await context.SaveChangesAsync();
            contactId = contact.Id;
        }

        await using (var context = CreateContext())
        {
            var repository = new ContactRepository(context);
            var contact = await repository.GetWithReferencesAsync(contactId, CancellationToken.None);
            contact!.Deactivate(DateTimeOffset.UtcNow);
            await repository.UpdateAsync(contact, CancellationToken.None);
            await SaveAsync(context);
        }

        await using (var context = CreateContext())
        {
            var read = await context.Contacts.SingleAsync(c => c.Id == contactId);
            Assert.False(read.IsActive);
        }
    }
}
