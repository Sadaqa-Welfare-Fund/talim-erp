using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Search;
using static Talim.Erp.Srm.Application.UnitTests.Search.SearchRows;

namespace Talim.Erp.Srm.Application.UnitTests.Search;

/// <summary>The shared page/palette naming step: ancestors → readable parents → names → users, in batches.</summary>
public class SearchHitNamerTests
{
    private static readonly SrmModule[] All = [.. Ardalis.SmartEnum.SmartEnum<SrmModule>.List];
    private static readonly Guid PartnerId = Guid.NewGuid();
    private static readonly Guid CampaignId = Guid.NewGuid();
    private static readonly Guid UserId = Guid.NewGuid();

    private readonly FakeSearchReadRepository _repository = new();
    private readonly FakeEntityNames _entityNames = new(new()
    {
        [new InteractionEntityReference(SrmModule.Partners, PartnerId)] = "Clean Water Initiative Kenya",
        [new InteractionEntityReference(SrmModule.Campaigns, CampaignId)] = "Water 2026",
    });
    private readonly FakeUserNames _userNames = new(new() { [UserId] = "Amina Yusuf" });

    private SearchHitNamer Namer() => new(_repository, _entityNames, _userNames);

    [Fact]
    public async Task An_unreadable_partners_name_is_never_requested()
    {
        var contact = Row(SrmModule.Contacts, partner: PartnerId);
        var project = Row(SrmModule.Projects, partner: PartnerId, campaign: CampaignId);

        var hits = await Namer().NameAsync(
            [contact, project], [], [.. All.Except([SrmModule.Partners])], CancellationToken.None);

        Assert.DoesNotContain(_entityNames.Asked, r => r.EntityType == SrmModule.Partners);
        Assert.Null(hits[0].Parent);
        Assert.Equal(("Campaigns", "Water 2026"), (hits[1].Parent!.EntityType, hits[1].Parent!.Name));
    }

    [Fact]
    public async Task Names_are_resolved_in_one_batch_each_and_order_is_kept()
    {
        var a = Row(SrmModule.Contacts, partner: PartnerId, responsible: UserId);
        var b = Row(SrmModule.Projects, partner: PartnerId, responsible: UserId);

        var hits = await Namer().NameAsync([a, b], [], All, CancellationToken.None);

        Assert.Equal([a.EntityId, b.EntityId], hits.Select(h => h.EntityId));
        Assert.Equal([new InteractionEntityReference(SrmModule.Partners, PartnerId)], _entityNames.Asked);
        Assert.Equal([UserId], Assert.Single(_userNames.Batches));
        Assert.All(hits, h => Assert.Equal("Amina Yusuf", h.Responsible!.Name));
    }

    [Fact]
    public async Task No_rows_asks_nothing()
    {
        var hits = await Namer().NameAsync([], [], All, CancellationToken.None);

        Assert.Empty(hits);
        Assert.Empty(_entityNames.Asked);
        Assert.Empty(_userNames.Batches);
    }
}
