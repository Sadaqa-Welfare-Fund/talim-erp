using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using Talim.Erp.Srm.Infrastructure.Search;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests.Search;

/// <summary>
/// The change capture against real EF and Postgres: a searchable write outside a transaction is refused before
/// anything reaches the database, a tag-only edit resolves to its owner, each transaction starts with a clean
/// set, a commit that would skip projection is refused, and catalogue writes are left alone.
/// <para>
/// Seeding goes through a context built <em>without</em> the interceptor, as every other integration test does.
/// </para>
/// </summary>
public sealed class SearchChangeCaptureInterceptorTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();
    private readonly SearchChangeCaptureInterceptor _interceptor = new();

    private Guid _countryId;
    private Guid _cityId;
    private Guid _partnerTypeId;
    private Guid _taggedPartnerId;

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreatePlainContext();
        await context.Database.MigrateAsync();

        var country = Country.Create($"Kenya-{Guid.NewGuid():N}", TestCatalogueCode.Next());
        var city = City.Create(country.Id, $"City-{Guid.NewGuid():N}");
        var partnerType = PartnerType.Create($"NGO-{Guid.NewGuid():N}");
        var red = Tag.Create($"Red-{Guid.NewGuid():N}");
        context.Countries.Add(country);
        context.Cities.Add(city);
        context.PartnerTypes.Add(partnerType);
        context.Tags.Add(red);
        await context.SaveChangesAsync();

        var tagged = PartnerTestData.ValidPartner(country.Id, city.Id, partnerType.Id, $"Tagged-{Guid.NewGuid():N}");
        tagged.SetTags([red.Id]);
        context.Partners.Add(tagged);
        await context.SaveChangesAsync();

        (_countryId, _cityId, _partnerTypeId, _taggedPartnerId) = (country.Id, city.Id, partnerType.Id, tagged.Id);
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreatePlainContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    private SrmDbContext CreateCapturingContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>()
            .UseNpgsql(_db.GetConnectionString())
            .AddInterceptors(_interceptor)
            .Options);

    private Partner NewPartner() =>
        PartnerTestData.ValidPartner(_countryId, _cityId, _partnerTypeId, $"New-{Guid.NewGuid():N}");

    private async Task<int> PartnerCountAsync()
    {
        await using var context = CreatePlainContext();
        return await context.Partners.CountAsync();
    }

    [Fact]
    public async Task Save_with_captured_keys_and_no_transaction_throws_before_writing()
    {
        var before = await PartnerCountAsync();
        await using var context = CreateCapturingContext();
        context.Partners.Add(NewPartner());

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => context.SaveChangesAsync());

        Assert.Equal("SRM writes must run inside TransactionBehavior", error.Message);
        Assert.Equal(before, await PartnerCountAsync());
    }

    [Fact]
    public void Synchronous_save_with_captured_keys_and_no_transaction_throws()
    {
        using var context = CreateCapturingContext();
        context.Partners.Add(NewPartner());

        var error = Assert.Throws<InvalidOperationException>(() => context.SaveChanges());

        Assert.Equal("SRM writes must run inside TransactionBehavior", error.Message);
    }

    [Fact]
    public async Task Added_root_inside_a_transaction_captures_its_own_key()
    {
        await using var context = CreateCapturingContext();
        var partner = NewPartner();
        context.Partners.Add(partner);

        await using var transaction = await context.Database.BeginTransactionAsync();
        await context.SaveChangesAsync();

        Assert.Equal([new SearchKey(SrmModule.Partners, partner.Id)], context.PendingSearchKeys);
    }

    [Fact]
    public async Task Tag_link_removal_resolves_owner_key()
    {
        await using var context = CreateCapturingContext();
        var partner = await new PartnerRepository(context).GetWithReferencesAsync(_taggedPartnerId, CancellationToken.None);
        partner!.SetTags([]);

        // Only the link row changes: the root stays Unchanged, so the key can only come from the link's FK.
        var changed = context.ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();
        Assert.All(changed, e => Assert.IsType<PartnerTag>(e.Entity));
        Assert.All(changed, e => Assert.Equal(EntityState.Deleted, e.State));
        Assert.NotEmpty(changed);

        await using var transaction = await context.Database.BeginTransactionAsync();
        await context.SaveChangesAsync();

        Assert.Equal([new SearchKey(SrmModule.Partners, _taggedPartnerId)], context.PendingSearchKeys);
    }

    [Fact]
    public async Task Owned_value_object_change_resolves_owner_key()
    {
        await using var context = CreateCapturingContext();
        var partner = await new PartnerRepository(context).GetWithReferencesAsync(_taggedPartnerId, CancellationToken.None);
        partner!.SetContactDetails(
            partner.Email,
            partner.Phone,
            Talim.Erp.SharedKernel.ValueObjects.Address.Create("2 Other St", null, _cityId, "NSW", "2001", _countryId),
            partner.Website);

        // The address is an owned entry of its own; the root row is untouched, so the key comes from ownership.
        context.ChangeTracker.DetectChanges();
        Assert.Equal(EntityState.Unchanged, context.Entry(partner).State);

        await using var transaction = await context.Database.BeginTransactionAsync();
        await context.SaveChangesAsync();

        Assert.Equal([new SearchKey(SrmModule.Partners, _taggedPartnerId)], context.PendingSearchKeys);
    }

    [Fact]
    public async Task Transaction_start_clears_pending_keys()
    {
        await using var context = CreateCapturingContext();
        context.PendingSearchKeys.Add(new SearchKey(SrmModule.Notes, Guid.NewGuid()));

        await using var transaction = await context.Database.BeginTransactionAsync();

        Assert.Empty(context.PendingSearchKeys);
    }

    [Fact]
    public async Task Joining_an_external_transaction_clears_pending_keys()
    {
        await using var context = CreateCapturingContext();
        context.PendingSearchKeys.Add(new SearchKey(SrmModule.Notes, Guid.NewGuid()));
        var connection = context.Database.GetDbConnection();
        await connection.OpenAsync();
        await using var external = await connection.BeginTransactionAsync();

        await context.Database.UseTransactionAsync(external);

        Assert.Empty(context.PendingSearchKeys);
    }

    [Fact]
    public void Synchronously_joining_an_external_transaction_clears_pending_keys()
    {
        using var context = CreateCapturingContext();
        context.PendingSearchKeys.Add(new SearchKey(SrmModule.Notes, Guid.NewGuid()));
        var connection = context.Database.GetDbConnection();
        connection.Open();
        using var external = connection.BeginTransaction();

        context.Database.UseTransaction(external);

        Assert.Empty(context.PendingSearchKeys);
    }

    [Fact]
    public async Task Commit_with_pending_keys_throws()
    {
        var before = await PartnerCountAsync();
        await using (var context = CreateCapturingContext())
        {
            context.Partners.Add(NewPartner());
            await using var transaction = await context.Database.BeginTransactionAsync();
            await context.SaveChangesAsync();

            await Assert.ThrowsAsync<InvalidOperationException>(() => transaction.CommitAsync());
        }

        Assert.Equal(before, await PartnerCountAsync());
    }

    [Fact]
    public async Task Ignored_entity_alone_captures_nothing_and_saves_without_transaction()
    {
        var name = $"Peru-{Guid.NewGuid():N}";
        await using (var context = CreateCapturingContext())
        {
            context.Countries.Add(Country.Create(name, TestCatalogueCode.Next()));

            await context.SaveChangesAsync();

            Assert.Empty(context.PendingSearchKeys);
        }

        await using var verify = CreatePlainContext();
        Assert.True(await verify.Countries.AnyAsync(c => c.Name == name));
    }
}
