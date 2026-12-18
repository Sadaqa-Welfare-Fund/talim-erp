using Talim.Erp.SharedKernel.ValueObjects;

namespace Talim.Erp.SharedKernel.UnitTests.ValueObjects;

/// <summary>
/// The address anchor is line 1 plus the country — the rule the contacts module states for its own location
/// ("a city still requires its country; the reverse is fine"). The city is the optional part, so a partner
/// whose city nobody recorded still has an address.
/// </summary>
public class AddressTests
{
    private static readonly Guid CountryId = Guid.NewGuid();
    private static readonly Guid CityId = Guid.NewGuid();

    [Fact]
    public void Create_WithoutCity_IsAccepted()
    {
        var address = Address.Create("1 George St", null, null, "NSW", "2000", CountryId);

        Assert.Null(address.CityId);
        Assert.Equal("1 George St", address.Line1);
        Assert.Equal(CountryId, address.CountryId);
    }

    [Fact]
    public void Create_WithoutLine1_Throws()
    {
        Assert.ThrowsAny<ArgumentException>(() => Address.Create("  ", null, CityId, null, null, CountryId));
    }

    [Fact]
    public void Create_WithoutCountry_Throws()
    {
        Assert.ThrowsAny<ArgumentException>(
            () => Address.Create("1 George St", null, CityId, null, null, Guid.Empty));
    }
}
