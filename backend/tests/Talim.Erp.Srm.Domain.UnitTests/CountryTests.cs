using Talim.Erp.Srm.Domain.Catalogues.Countries;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;

namespace Talim.Erp.Srm.Domain.UnitTests;

// The Country catalogue aggregate: create defaults to active and trims the name,
// full-replaces on update, and toggles active state through dedicated methods.
public class CountryTests
{
    [Fact]
    public void Create_DefaultsToActive_AndTrims()
    {
        var country = Country.Create("  Australia  ", TestCatalogueCode.Next());

        Assert.Equal("Australia", country.Name);
        Assert.True(country.IsActive);
    }

    [Fact]
    public void Create_CanStartInactive()
    {
        var country = Country.Create("Australia", TestCatalogueCode.Next(), isActive: false);

        Assert.False(country.IsActive);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_MissingName_Throws(string name)
    {
        Assert.ThrowsAny<ArgumentException>(() => Country.Create(name, TestCatalogueCode.Next()));
    }

    [Fact]
    public void Update_ReplacesEditableFields_AndTrims()
    {
        var country = Country.Create("Australia", TestCatalogueCode.Next());

        country.Update(" Kenya ", TestCatalogueCode.Next(), isActive: false);

        Assert.Equal("Kenya", country.Name);
        Assert.False(country.IsActive);
    }

    [Fact]
    public void Update_MissingName_Throws()
    {
        var country = Country.Create("Australia", TestCatalogueCode.Next());

        Assert.ThrowsAny<ArgumentException>(() => country.Update("", TestCatalogueCode.Next(), isActive: true));
    }

    [Fact]
    public void Deactivate_ThenActivate_TogglesActiveState()
    {
        var country = Country.Create("Australia", TestCatalogueCode.Next());

        country.Deactivate();
        Assert.False(country.IsActive);

        country.Activate();
        Assert.True(country.IsActive);
    }
}
