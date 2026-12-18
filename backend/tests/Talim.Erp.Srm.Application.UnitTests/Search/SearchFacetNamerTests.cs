using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Search;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;

namespace Talim.Erp.Srm.Application.UnitTests.Search;

/// <summary>
/// Labelling the field facets (spec §4.4): one batched lookup per facet, skipped when the facet is empty; counts and
/// order kept; an unresolvable label falls back to the id; statuses take the selected type's display name.
/// </summary>
public class SearchFacetNamerTests
{
    private static readonly Tag Wash = Tag.Create("WASH");
    private static readonly Tag Health = Tag.Create("Health");
    private static readonly Country Kenya = Country.Create("Kenya", "KEN");
    private static readonly Guid Amina = Guid.NewGuid();

    [Fact]
    public async Task Tags_countries_and_users_are_labelled_in_one_batch_each_keeping_counts_and_order()
    {
        var names = new FacetNames([Wash, Health], [Kenya], new FakeUserNames(new() { [Amina] = "Amina Yusuf" }));
        var counts = new SearchFacetCounts(
            null,
            [new SearchIdCount(Health.Id, 5), new SearchIdCount(Wash.Id, 3)],
            [new SearchIdCount(Kenya.Id, 4)],
            [new SearchIdCount(Amina, 2)]);

        var facets = await names.Namer.NameAsync(counts, null, CancellationToken.None);

        Assert.Equal([(Health.Id, "Health", 5), (Wash.Id, "WASH", 3)], facets.Tags.Select(f => (f.Id, f.Name, f.Count)));
        Assert.Equal([(Kenya.Id, "Kenya", 4)], facets.Countries.Select(f => (f.Id, f.Name, f.Count)));
        Assert.Equal([(Amina, "Amina Yusuf", 2)], facets.Responsible.Select(f => (f.Id, f.Name, f.Count)));
        Assert.Null(facets.Status);

        names.Tags.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Once);
        names.Countries.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Once);
        Assert.Single(names.Users.Batches);
    }

    [Fact]
    public async Task An_unresolvable_label_falls_back_to_the_id()
    {
        var names = new FacetNames();
        var tag = Guid.NewGuid();
        var country = Guid.NewGuid();
        var user = Guid.NewGuid();

        var facets = await names.Namer.NameAsync(
            new SearchFacetCounts(
                null, [new SearchIdCount(tag, 1)], [new SearchIdCount(country, 1)], [new SearchIdCount(user, 1)]),
            null,
            CancellationToken.None);

        Assert.Equal(tag.ToString(), Assert.Single(facets.Tags).Name);
        Assert.Equal(country.ToString(), Assert.Single(facets.Countries).Name);
        Assert.Equal(user.ToString(), Assert.Single(facets.Responsible).Name);
    }

    [Fact]
    public async Task Empty_facets_ask_nothing()
    {
        var names = new FacetNames();

        var facets = await names.Namer.NameAsync(SearchFacetCounts.Empty, null, CancellationToken.None);

        Assert.Empty(facets.Tags);
        Assert.Empty(facets.Countries);
        Assert.Empty(facets.Responsible);
        Assert.Null(facets.Status);
        names.Tags.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
        names.Countries.Verify(
            r => r.ListByIdsAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.Empty(names.Users.Batches);
    }

    [Theory]
    [InlineData("Projects", "InProgress", "In Progress")]
    [InlineData("Contacts", "Inactive", "Inactive")]
    [InlineData("Projects", "Gone", "Gone")]
    public async Task Statuses_take_the_selected_types_display_name_or_their_stored_name(
        string type, string key, string displayName)
    {
        var names = new FacetNames();

        var facets = await names.Namer.NameAsync(
            SearchFacetCounts.Empty with { Statuses = [new SearchKeyCount(key, 7)] },
            SrmModule.FromName(type),
            CancellationToken.None);

        var status = Assert.Single(facets.Status!);
        Assert.Equal((key, displayName, 7), (status.Key, status.DisplayName, status.Count));
    }
}
