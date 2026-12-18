using Talim.Erp.Srm.Application.Features.Catalogues.Countries.Commands.CreateCountries;
using Talim.Erp.Srm.Application.Features.Catalogues.Countries.Commands.UpdateCountry;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;

namespace Talim.Erp.Srm.Application.UnitTests;

// The country validators used to allow 200 characters while the column held 120, so a 121-200 character name
// passed validation and died on INSERT as an unhandled 500. These pin the boundary at the length the aggregate
// declares — asserting against Country.MaxNameLength rather than a literal, so raising the column later moves
// the test with it instead of leaving it asserting a stale number.
public class CountryNameLengthValidatorTests
{
    private readonly CreateCountriesCommandValidator _create = new();
    private readonly UpdateCountryCommandValidator _update = new();

    private static string NameOf(int length) => new('a', length);

    [Fact]
    public void Create_NameAtMaxLength_Passes()
    {
        var result = _create.Validate(
            new CreateCountriesCommand([new CountryInput(NameOf(Country.MaxNameLength), "YEM")]));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Create_NameOverMaxLength_Fails()
    {
        var result = _create.Validate(
            new CreateCountriesCommand([new CountryInput(NameOf(Country.MaxNameLength + 1), "YEM")]));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Update_NameAtMaxLength_Passes()
    {
        var result = _update.Validate(
            new UpdateCountryCommand(Guid.NewGuid(), NameOf(Country.MaxNameLength), "YEM", IsActive: true));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Update_NameOverMaxLength_Fails()
    {
        var result = _update.Validate(
            new UpdateCountryCommand(Guid.NewGuid(), NameOf(Country.MaxNameLength + 1), "YEM", IsActive: true));

        Assert.False(result.IsValid);
    }

    // The bug was that the validators were one number and the column another. This pins the value itself, so
    // dropping the constant back to 200 fails here even though the two assertions above would still pass.
    [Fact]
    public void MaxNameLength_MatchesTheColumn()
    {
        Assert.Equal(120, Country.MaxNameLength);
    }
}
