using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Contacts.Queries.GetContactStatistics;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Aggregates;
using Talim.Erp.Srm.Domain.Contacts.Enums;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// What the handler adds on top of the repository's raw counts: the closed axes' missing members, the open axes'
/// order, and the catalogue names. That the counts are right is settled against real Postgres.
/// </summary>
public class ContactStatisticsHandlerTests
{
    private static readonly Guid Kenya = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Australia = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Swahili = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private readonly Mock<IContactRepository> _repository = new();
    private readonly Mock<ICountryRepository> _countries = new();
    private readonly Mock<ILanguageRepository> _languages = new();

    private GetContactStatisticsQueryHandler Handler(ContactStatisticCounts counts)
    {
        _repository.Setup(r => r.GetStatisticsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(counts);

        _countries
            .Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([Named(Country.Create("Kenya", "KEN"), Kenya), Named(Country.Create("Australia", "AUS"), Australia)]);
        _languages
            .Setup(r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([Named(Language.Create("Swahili"), Swahili)]);

        return new GetContactStatisticsQueryHandler(_repository.Object, _countries.Object, _languages.Object);
    }

    /// <summary>Catalogue ids are database-assigned, so a fake needs the id forced to a known value.</summary>
    private static T Named<T>(T row, Guid id)
    {
        typeof(T).GetProperty("Id")!.SetValue(row, id);
        return row;
    }

    private static ContactStatisticCounts Counts(
        int total = 0,
        int active = 0,
        int linkedToPartner = 0,
        int primaryForPartner = 0,
        int whatsappReachable = 0,
        int emergencyContactOnFile = 0,
        IReadOnlyDictionary<ContactType, int>? byContactType = null,
        IReadOnlyDictionary<ContactChannel, int>? byPreferredChannel = null,
        IReadOnlyDictionary<Guid, int>? byCountry = null,
        IReadOnlyDictionary<Guid, int>? withLanguage = null,
        int contactTypeUnspecified = 0,
        int preferredChannelUnspecified = 0,
        int countryUnspecified = 0) =>
        new(total, active, linkedToPartner, primaryForPartner, whatsappReachable, emergencyContactOnFile,
            byContactType ?? new Dictionary<ContactType, int>(),
            byPreferredChannel ?? new Dictionary<ContactChannel, int>(),
            byCountry ?? new Dictionary<Guid, int>(),
            withLanguage ?? new Dictionary<Guid, int>(),
            contactTypeUnspecified,
            preferredChannelUnspecified,
            countryUnspecified);

    [Fact]
    public async Task Closed_axes_carry_every_member_in_member_order()
    {
        var handler = Handler(Counts(
            total: 5,
            byContactType: new Dictionary<ContactType, int> { [ContactType.Finance] = 5 },
            byPreferredChannel: new Dictionary<ContactChannel, int> { [ContactChannel.Email] = 5 }));

        var result = await handler.Handle(new GetContactStatisticsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            ["Primary", "Finance", "Technical", "Operations", "Emergency", "Other", "Unspecified"],
            result.Value.ByContactType.Select(b => b.Id));
        Assert.Equal(["Phone", "Email", "WhatsApp", "Unspecified"], result.Value.ByPreferredChannel.Select(b => b.Id));
        Assert.Equal([0, 5, 0, 0, 0, 0, 0], result.Value.ByContactType.Select(b => b.Count));
    }

    [Fact]
    public async Task The_response_carries_no_status_member()
    {
        // A contact has no lifecycle. Activity is the scalar, and there is deliberately no synthesised
        // two-bucket partition standing in for it — `id: "true"` is not something a UI can render.
        var handler = Handler(Counts(total: 10, active: 8));

        var result = await handler.Handle(new GetContactStatisticsQuery(), CancellationToken.None);

        Assert.Equal(10, result.Value.Total);
        Assert.Equal(8, result.Value.Active);
        Assert.DoesNotContain(
            result.Value.GetType().GetProperties(),
            p => p.Name.Contains("Status", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Open_axes_are_named_and_ordered_by_count()
    {
        var handler = Handler(Counts(
            total: 9,
            byCountry: new Dictionary<Guid, int> { [Kenya] = 3, [Australia] = 6 },
            withLanguage: new Dictionary<Guid, int> { [Swahili] = 4 }));

        var result = await handler.Handle(new GetContactStatisticsQuery(), CancellationToken.None);

        // countryUnspecified defaults to 0 here, so the open axis omits the bucket entirely rather than
        // publishing it at zero — see Country_bucket_is_omitted_when_no_contact_lacks_it below for the case
        // this pins down.
        Assert.Equal(["Australia", "Kenya"], result.Value.ByCountry.Select(b => b.Name));
        Assert.Equal([6, 3], result.Value.ByCountry.Select(b => b.Count));
        Assert.Equal("Swahili", Assert.Single(result.Value.WithLanguage).Name);
    }

    [Fact]
    public async Task A_standalone_contact_is_absent_from_linkedToPartner_without_disturbing_a_partition()
    {
        // Four contacts, two linked. The partition still covers all four — being unlinked is not a bucket.
        var handler = Handler(Counts(
            total: 4,
            linkedToPartner: 2,
            byCountry: new Dictionary<Guid, int> { [Kenya] = 4 }));

        var result = await handler.Handle(new GetContactStatisticsQuery(), CancellationToken.None);

        Assert.Equal(2, result.Value.LinkedToPartner);
        Assert.Equal(result.Value.Total, result.Value.ByCountry.Sum(b => b.Count));
    }

    [Fact]
    public async Task Scalars_pass_through_untouched()
    {
        var handler = Handler(Counts(
            total: 340, active: 312, linkedToPartner: 280, primaryForPartner: 74,
            whatsappReachable: 190, emergencyContactOnFile: 45));

        var result = await handler.Handle(new GetContactStatisticsQuery(), CancellationToken.None);

        Assert.Equal(340, result.Value.Total);
        Assert.Equal(312, result.Value.Active);
        Assert.Equal(280, result.Value.LinkedToPartner);
        Assert.Equal(74, result.Value.PrimaryForPartner);
        Assert.Equal(190, result.Value.WhatsappReachable);
        Assert.Equal(45, result.Value.EmergencyContactOnFile);
    }

    [Fact]
    public async Task An_empty_module_still_returns_every_closed_member()
    {
        var handler = Handler(Counts());

        var result = await handler.Handle(new GetContactStatisticsQuery(), CancellationToken.None);

        Assert.Equal(0, result.Value.Total);
        Assert.Equal(7, result.Value.ByContactType.Count);
        Assert.Equal(4, result.Value.ByPreferredChannel.Count);
        // Closed axes always carry their Unspecified bucket, even at zero — that is the whole point of a
        // closed axis's contract, publishing every member including the zeros. The open axis has the opposite
        // contract: only values in use are published, so with nothing seeded and no absences reported it stays
        // genuinely empty.
        Assert.Empty(result.Value.ByCountry);
        Assert.Empty(result.Value.WithLanguage);
    }

    [Fact]
    public async Task Unspecified_lands_last_on_the_closed_axes_and_first_on_the_open_one()
    {
        var country = Guid.NewGuid();
        var handler = Handler(Counts(
            total: 10,
            byContactType: new Dictionary<ContactType, int> { [ContactType.Primary] = 6 },
            byPreferredChannel: new Dictionary<ContactChannel, int> { [ContactChannel.Email] = 6 },
            byCountry: new Dictionary<Guid, int> { [country] = 6 },
            contactTypeUnspecified: 4,
            preferredChannelUnspecified: 4,
            countryUnspecified: 4));

        var result = await handler.Handle(new GetContactStatisticsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);

        // Closed axes: every member in member order, then the synthetic bucket. It is not a member, and
        // ContactType.Other already sits at value 99 — appending keeps the enum's own order untouched.
        Assert.Equal("Unspecified", result.Value.ByContactType[^1].Id);
        Assert.Equal(4, result.Value.ByContactType[^1].Count);
        Assert.Equal("Unspecified", result.Value.ByPreferredChannel[^1].Id);

        // Open axis: pinned FIRST, outside the count ordering. A client that caps an open axis trusts the
        // server's ordering and discards the tail — appending would make "how many are incomplete" the first
        // number to disappear.
        Assert.Equal("Unspecified", result.Value.ByCountry[0].Id);
        Assert.Equal(4, result.Value.ByCountry[0].Count);

        // The partition still holds, which is the whole point of counting the absences rather than dropping them.
        Assert.Equal(10, result.Value.ByContactType.Sum(b => b.Count));
        Assert.Equal(10, result.Value.ByPreferredChannel.Sum(b => b.Count));
        Assert.Equal(10, result.Value.ByCountry.Sum(b => b.Count));
    }

    [Fact]
    public async Task Country_bucket_is_omitted_when_no_contact_lacks_it()
    {
        // Real data on the open axis, but every contact has a country — countryUnspecified stays at its
        // default of 0. Paired with the test above, which proves the bucket IS there and first when the count
        // is positive: together they pin down that its presence is data-dependent, unlike the closed axes.
        var handler = Handler(Counts(
            total: 6,
            byCountry: new Dictionary<Guid, int> { [Kenya] = 6 }));

        var result = await handler.Handle(new GetContactStatisticsQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.ByCountry);
        Assert.Equal("Kenya", result.Value.ByCountry[0].Name);
        Assert.DoesNotContain(result.Value.ByCountry, b => b.Id == "Unspecified");
    }
}
