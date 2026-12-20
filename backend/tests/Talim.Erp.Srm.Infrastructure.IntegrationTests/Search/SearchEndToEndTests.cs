using Microsoft.EntityFrameworkCore;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Search;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Search.Queries.SearchRecords;
using Talim.Erp.Srm.Domain.Contacts.Enums;
using Talim.Erp.Srm.Infrastructure.Persistence;
using Talim.Erp.Srm.Infrastructure.Repositories;
using Talim.Erp.Srm.Infrastructure.Search;

namespace Talim.Erp.Srm.Infrastructure.IntegrationTests.Search;

/// <summary>
/// The whole chain in one place: a command through the transaction behavior writes a partner and its contact, the
/// projection indexes them, and the search page — the real read side, namer and handler — finds the contact by
/// its phone typed either way, with its parent shown only when the caller may read partners.
/// </summary>
public sealed class SearchEndToEndTests(SearchCaptureFixture world)
    : IClassFixture<SearchCaptureFixture>, IAsyncLifetime
{
    private const string FormattedPhone = "0712 345 678";

    private readonly SearchTestHarness _harness = new(world);

    public async Task InitializeAsync()
    {
        await using var context = _harness.CreatePlainContext();
        await context.Database.ExecuteSqlRawAsync("TRUNCATE \"SearchDocuments\"");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [InlineData("0712345678")]
    [InlineData("0712 345")]
    public async Task A_contact_created_through_the_behavior_is_found_by_its_phone_with_its_partner_as_parent(
        string q)
    {
        var (partnerId, partnerName, contactId) = await CreatePartnerWithContactAsync();

        var hit = Assert.Single(await SearchAsync(q, SrmModule.List.ToList()), h => h.EntityId == contactId);

        Assert.Equal(SrmModule.Contacts.Name, hit.EntityType);
        Assert.NotNull(hit.Parent);
        Assert.Equal(SrmModule.Partners.Name, hit.Parent.EntityType);
        Assert.Equal(partnerId, hit.Parent.EntityId);
        Assert.Equal(partnerName, hit.Parent.Name);
    }

    [Theory]
    [InlineData("0712345678")]
    [InlineData("0712 345")]
    public async Task Without_partners_read_the_contact_is_found_with_no_parent(string q)
    {
        var (_, _, contactId) = await CreatePartnerWithContactAsync();

        var readable = SrmModule.List.Where(m => m != SrmModule.Partners).ToList();
        var hit = Assert.Single(await SearchAsync(q, readable), h => h.EntityId == contactId);

        Assert.Null(hit.Parent);
    }

    private async Task<(Guid PartnerId, string PartnerName, Guid ContactId)> CreatePartnerWithContactAsync()
    {
        var partner = _harness.NewPartner();
        var contact = ContactTestData.ValidContact(world.CountryId, world.CityId, $"Amina-{Guid.NewGuid():N}");
        contact.SetChannels(
            ContactTestData.ValidEmail(), PhoneNumber.Create(FormattedPhone), null, null, ContactChannel.Phone);
        contact.LinkToPartner(partner.Id, SearchTestHarness.T0);

        await _harness.RunAsync(
            context =>
            {
                context.Partners.Add(partner);
                context.Contacts.Add(contact);
                return Task.CompletedTask;
            },
            SearchTestHarness.T0);

        return (partner.Id, partner.Name, contact.Id);
    }

    private async Task<IReadOnlyCollection<SearchHitDto>> SearchAsync(
        string q, IReadOnlyCollection<SrmModule> readable)
    {
        await using var context = _harness.CreatePlainContext();
        var search = new SearchReadRepository(context);
        var handler = new SearchRecordsQueryHandler(
            search,
            new SearchHitNamer(search, EntityNames(context), new NoUserNames()),
            new SearchFacetNamer(new TagRepository(context), new CountryRepository(context), new NoUserNames()),
            new FixedClock(SearchTestHarness.T0));

        var result = await handler.Handle(
            new SearchRecordsQuery(q, null, null, readable, null, 1, 20), CancellationToken.None);

        Assert.True(result.IsSuccess, string.Join("; ", result.ValidationErrors.Select(e => e.ErrorMessage)));
        return result.Value.Page.Items;
    }

    private static InteractionEntityNameResolver EntityNames(SrmDbContext context) => new(
        new PartnerRepository(context),
        new ContactRepository(context),
        new CampaignRepository(context),
        new ProjectRepository(context),
        new TaskRepository(context));

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
