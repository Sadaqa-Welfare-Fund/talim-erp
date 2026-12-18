using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;
using Talim.Erp.Srm.Domain.Contacts.Enums;
using Talim.Erp.Srm.Domain.Partners.Aggregates;
using Talim.Erp.Srm.Infrastructure.Persistence;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests;

/// <summary>
/// What the change probe actually sees, against real EF and real Postgres.
/// <para>
/// Half of these assert a <strong>limitation</strong> rather than a capability: owned value objects and child
/// collections are separate change-tracker entries and do not reach the aggregate's own entry. They are pinned
/// deliberately, so that improving detection later is a test somebody edits on purpose rather than a behaviour
/// that shifts under the aggregates relying on it.
/// </para>
/// </summary>
public sealed class AggregateChangeProbePersistenceTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:16-alpine").Build();

    private Guid _partnerId;
    private Guid _countryId;
    private Guid _cityId;
    private Guid _otherCountryId;
    private Guid _otherPartnerTypeId;

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        var country = Country.Create($"Australia-{Guid.NewGuid():N}", TestCatalogueCode.Next());
        var other = Country.Create($"Kenya-{Guid.NewGuid():N}", TestCatalogueCode.Next());
        var city = City.Create(country.Id, $"Sydney-{Guid.NewGuid():N}");
        var type = PartnerType.Create($"NGO-{Guid.NewGuid():N}");
        var otherType = PartnerType.Create($"Government-{Guid.NewGuid():N}");
        context.Countries.AddRange(country, other);
        context.Cities.Add(city);
        context.PartnerTypes.AddRange(type, otherType);
        await context.SaveChangesAsync();

        (_countryId, _otherCountryId, _cityId, _otherPartnerTypeId) =
            (country.Id, other.Id, city.Id, otherType.Id);

        var partner = PartnerTestData.ValidPartner(country.Id, city.Id, type.Id, "Acme Relief", Now);
        partner.SetCountries([country.Id]);
        context.Partners.Add(partner);
        await context.SaveChangesAsync();
        _partnerId = partner.Id;
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private SrmDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<SrmDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    private async Task<(Partner Partner, IAggregateChangeProbe Probe, SrmDbContext Context)> TrackedAsync()
    {
        var context = CreateContext();
        var partner = await context.Partners
            .Include(p => p.Countries)
            .SingleAsync(p => p.Id == _partnerId);

        return (partner, new AggregateChangeProbe(context), context);
    }

    [Fact]
    public async Task An_untouched_aggregate_reports_nothing()
    {
        var (partner, probe, context) = await TrackedAsync();
        await using var _ = context;

        Assert.Empty(probe.ModifiedPropertyNames(partner));
    }

    [Fact]
    public async Task A_changed_scalar_is_reported_by_name()
    {
        var (partner, probe, context) = await TrackedAsync();
        await using var _ = context;

        partner.Rename("Acme Global");

        Assert.Equal(["Name"], probe.ModifiedPropertyNames(partner));
    }

    /// <summary>Restating a value is not a change. The probe reads the tracker, so this is EF's answer rather
    /// than one this code computes — which is the reason a re-saved form produces no field names.</summary>
    [Fact]
    public async Task A_property_set_to_the_value_it_already_holds_is_not_reported()
    {
        var (partner, probe, context) = await TrackedAsync();
        await using var _ = context;

        partner.Rename(partner.Name);

        Assert.Empty(probe.ModifiedPropertyNames(partner));
    }

    /// <summary>
    /// The documented blindness, pinned to what it actually is: an <c>OwnsOne</c> type spans several columns and
    /// gets a change-tracker entry of its own, so replacing the address leaves the root entry untouched.
    /// <para>
    /// This is narrower than "value objects". A value object mapped through a converter to a single column —
    /// <c>Email</c>, <c>Phone</c>, the SmartEnums — is an ordinary scalar of the root and <em>is</em> detected;
    /// the next test pins that. The line runs between one column and several, not between primitives and value
    /// objects, and both sides are asserted so neither drifts unnoticed.
    /// </para>
    /// </summary>
    [Fact]
    public async Task A_multi_column_owned_type_change_alone_is_not_detected()
    {
        var (partner, probe, context) = await TrackedAsync();
        await using var _ = context;

        partner.SetContactDetails(
            partner.Email,
            partner.Phone,
            Address.Create("9 Pitt St", null, _cityId, "NSW", "2001", _countryId),
            partner.Website);

        Assert.Empty(probe.ModifiedPropertyNames(partner));
    }

    /// <summary>A single-column converted value object is a scalar of the root, and is reported like one. Only
    /// its name reaches the caller — the address itself never leaves the aggregate.</summary>
    [Fact]
    public async Task A_single_column_converted_value_object_is_detected()
    {
        var (partner, probe, context) = await TrackedAsync();
        await using var _ = context;

        partner.SetContactDetails(
            EmailAddress.Create("new@acme.org"),
            PhoneNumber.Create("+61400000009"),
            partner.Address,
            partner.Website);

        var detected = probe.ModifiedPropertyNames(partner);

        Assert.Contains("Email", detected);
        Assert.Contains("Phone", detected);
        Assert.DoesNotContain("Address", detected);
        Assert.DoesNotContain(detected, name => name.Contains('@', StringComparison.Ordinal));
    }

    /// <summary>The same blindness for child collections: the operating countries are link rows with entries of
    /// their own.</summary>
    [Fact]
    public async Task A_collection_change_alone_is_not_detected()
    {
        var (partner, probe, context) = await TrackedAsync();
        await using var _ = context;

        partner.SetCountries([_otherCountryId]);

        Assert.Empty(probe.ModifiedPropertyNames(partner));
    }

    /// <summary>A mixed edit reports the part it can see, and does not pretend to be the whole edit.</summary>
    [Fact]
    public async Task A_mixed_edit_reports_the_scalars_it_can_see()
    {
        var (partner, probe, context) = await TrackedAsync();
        await using var _ = context;

        partner.Rename("Acme Global");
        partner.SetPartnerType(_otherPartnerTypeId);
        partner.SetCountries([_otherCountryId]);
        partner.SetContactDetails(
            partner.Email,
            partner.Phone,
            Address.Create("9 Pitt St", null, _cityId, "NSW", "2001", _countryId),
            partner.Website);

        var detected = probe.ModifiedPropertyNames(partner);

        Assert.Contains("Name", detected);
        Assert.Contains("PartnerTypeId", detected);
        Assert.DoesNotContain("Countries", detected);
        Assert.DoesNotContain("Address", detected);
    }

    /// <summary>An aggregate the context is not tracking reads as "nothing detected" rather than throwing —
    /// the same answer the contract gives for anything it cannot see.</summary>
    [Fact]
    public async Task An_untracked_aggregate_reports_nothing()
    {
        await using var context = CreateContext();
        var probe = new AggregateChangeProbe(context);
        var detached = PartnerTestData.ValidPartner(_countryId, _cityId, _otherPartnerTypeId, "Detached", Now);

        detached.Rename("Renamed while detached");

        Assert.Empty(probe.ModifiedPropertyNames(detached));
    }

    private async Task<ContactAggregate> SeedContactWithTypeAsync(SrmDbContext context)
    {
        var contact = ContactTestData.MinimalContact(_countryId, _cityId, "Amina Yusuf");
        contact.SetContactType(ContactType.Primary);
        context.Contacts.Add(contact);
        await context.SaveChangesAsync();
        return contact;
    }

    /// <summary>
    /// Proves the design's central claim: no new domain event was introduced for Task 3, because
    /// <c>RecordUpdated</c> plus this probe already log whichever fields moved — including a scalar that moves
    /// TO null, not just away from one. If this failed, clearing a contact's type would read as "nothing
    /// changed" in the activity feed, which is a defect no other test in this suite would catch.
    /// </summary>
    [Fact]
    public async Task Clearing_a_contact_type_is_reported_as_a_changed_property()
    {
        await using var context = CreateContext();
        var seeded = await SeedContactWithTypeAsync(context);

        seeded.SetContactType(null);

        var changed = new AggregateChangeProbe(context).ModifiedPropertyNames(seeded);

        Assert.Contains(nameof(ContactAggregate.ContactType), changed);
    }
}
