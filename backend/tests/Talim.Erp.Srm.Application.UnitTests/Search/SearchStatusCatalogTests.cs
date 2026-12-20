using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Search;

namespace Talim.Erp.Srm.Application.UnitTests.Search;

/// <summary>The one status table: a stored status reads its type's display name, anything else reads none.</summary>
public class SearchStatusCatalogTests
{
    [Theory]
    [InlineData("Partners", "Suspended", "Suspended")]
    [InlineData("Campaigns", "Active", "Active")]
    [InlineData("Projects", "InProgress", "In Progress")]
    [InlineData("Tasks", "InProgress", "In Progress")]
    [InlineData("Contacts", "Active", "Active")]
    [InlineData("Contacts", "Inactive", "Inactive")]
    public void A_known_status_has_its_display_name(string type, string status, string expected)
    {
        Assert.Equal(expected, SearchStatusCatalog.DisplayName(SrmModule.FromName(type), status));
    }

    [Theory]
    [InlineData("Projects", null)]
    [InlineData("Projects", "Bogus")]
    [InlineData("Contacts", "Archived")]
    [InlineData("Notes", "Active")]
    [InlineData("Documents", null)]
    public void An_absent_or_unknown_status_has_no_display_name(string type, string? status)
    {
        Assert.Null(SearchStatusCatalog.DisplayName(SrmModule.FromName(type), status));
    }

    [Fact]
    public void Names_and_display_names_come_from_the_same_table()
    {
        Assert.Equal(SearchStatusCatalog.Statuses.Keys, SearchStatusCatalog.ByType.Keys);
        foreach (var (type, statuses) in SearchStatusCatalog.Statuses)
        {
            Assert.Equal(statuses.Select(s => s.Name), SearchStatusCatalog.ByType[type]);
        }
    }
}
