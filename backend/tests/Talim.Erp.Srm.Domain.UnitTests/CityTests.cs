using CityAggregate = Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates.City;

namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>
/// The city catalogue aggregate: parented, trimmed, retirable through Update, and immutable in its parent —
/// the same contract the assessment criterion pins, minus the code field cities deliberately lack.
/// </summary>
public class CityTests
{
    [Fact]
    public void Create_TrimsTheName_AndIsBornActive()
    {
        var countryId = Guid.NewGuid();

        var city = CityAggregate.Create(countryId, "  Zinder  ");

        Assert.Equal("Zinder", city.Name);
        Assert.Equal(countryId, city.CountryId);
        Assert.True(city.IsActive);
    }

    [Fact]
    public void Create_RequiresARealParentAndName()
    {
        Assert.ThrowsAny<ArgumentException>(() => CityAggregate.Create(Guid.Empty, "Zinder"));
        Assert.ThrowsAny<ArgumentException>(() => CityAggregate.Create(Guid.NewGuid(), "   "));
    }

    [Fact]
    public void Update_FullReplacesNameAndActiveState_AndTrims()
    {
        var city = CityAggregate.Create(Guid.NewGuid(), "Zinder");

        city.Update("  Agadez  ", isActive: false);

        Assert.Equal("Agadez", city.Name);
        Assert.False(city.IsActive);
    }

    /// <summary>The parent link is immutable: Update does not take it and no setter exposes it — a mis-filed
    /// city is retired and recreated under the right country.</summary>
    [Fact]
    public void Update_LeavesTheCountryUntouched()
    {
        var countryId = Guid.NewGuid();
        var city = CityAggregate.Create(countryId, "Zinder");

        city.Update("Agadez", isActive: true);

        Assert.Equal(countryId, city.CountryId);
    }
}
