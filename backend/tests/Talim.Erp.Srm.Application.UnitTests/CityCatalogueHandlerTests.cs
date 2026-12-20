using Ardalis.Result;
using Ardalis.Specification;
using Moq;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Catalogues.Cities.Commands.CreateCities;
using Talim.Erp.Srm.Application.Features.Catalogues.Cities.Commands.UpdateCity;
using Talim.Erp.Srm.Application.Features.Catalogues.Cities.Queries.ListCities;
using CityAggregate = Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates.City;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The city catalogue's application rules, mirroring the assessment-criteria pins: parent-missing is Invalid
/// (an input the caller fixes, not a located resource), bulk create dedupes in-payload and skips existing
/// within the country, empty-after-dedupe is a success no-op, and the list demands its country scope.
/// </summary>
public class CityCatalogueHandlerTests
{
    private readonly Mock<ICityRepository> _cities = new();
    private readonly Mock<ICountryRepository> _countries = new();

    private CreateCitiesCommandHandler CreateHandler() => new(_cities.Object, _countries.Object);

    private void CountryExists(bool exists) =>
        _countries
            .Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(exists);

    private void ExistingCities(params CityAggregate[] existing) =>
        _cities
            .Setup(r => r.ListAsync(It.IsAny<ISpecification<CityAggregate>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing.ToList());

    [Fact]
    public async Task An_unknown_country_is_invalid_not_notfound()
    {
        CountryExists(false);

        var result = await CreateHandler().Handle(
            new CreateCitiesCommand(Guid.NewGuid(), ["Zinder"]), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        _cities.Verify(
            r => r.AddRangeAsync(It.IsAny<IEnumerable<CityAggregate>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Bulk_create_dedupes_in_payload_and_skips_existing_within_the_country()
    {
        var countryId = Guid.NewGuid();
        CountryExists(true);
        ExistingCities(CityAggregate.Create(countryId, "Zinder"));
        IEnumerable<CityAggregate>? inserted = null;
        _cities
            .Setup(r => r.AddRangeAsync(It.IsAny<IEnumerable<CityAggregate>>(), It.IsAny<CancellationToken>()))
            .Callback<IEnumerable<CityAggregate>, CancellationToken>((rows, _) => inserted = rows.ToList())
            .ReturnsAsync((IEnumerable<CityAggregate> rows, CancellationToken _) => rows.ToList());

        var result = await CreateHandler().Handle(
            new CreateCitiesCommand(countryId, ["Zinder", "zinder", "Agadez", " agadez "]), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        var row = Assert.Single(inserted!);
        Assert.Equal("Agadez", row.Name);
        Assert.Equal(countryId, row.CountryId);
    }

    /// <summary>Idempotent no-op: every name already exists (or the payload collapses to nothing) — success,
    /// nothing inserted, nothing reported.</summary>
    [Fact]
    public async Task Empty_after_dedupe_succeeds_without_inserting()
    {
        var countryId = Guid.NewGuid();
        CountryExists(true);
        ExistingCities(CityAggregate.Create(countryId, "Zinder"));

        var result = await CreateHandler().Handle(
            new CreateCitiesCommand(countryId, ["zinder", "  "]), CancellationToken.None);

        Assert.Equal(ResultStatus.Ok, result.Status);
        _cities.Verify(
            r => r.AddRangeAsync(It.IsAny<IEnumerable<CityAggregate>>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task Update_on_unknown_id_is_notfound()
    {
        _cities.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((CityAggregate?)null);

        var result = await new UpdateCityCommandHandler(_cities.Object).Handle(
            new UpdateCityCommand(Guid.NewGuid(), "Agadez", true), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task Update_rejects_a_name_collision_within_the_same_country()
    {
        var countryId = Guid.NewGuid();
        var city = CityAggregate.Create(countryId, "Zinder");
        var other = CityAggregate.Create(countryId, "Agadez");
        _cities.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(city);
        _cities.Setup(r => r.FirstOrDefaultAsync(It.IsAny<ISpecification<CityAggregate>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(other);

        var result = await new UpdateCityCommandHandler(_cities.Object).Handle(
            new UpdateCityCommand(city.Id, "Agadez", true), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
    }

    /// <summary>The one deliberate divergence from the flat catalogues: the list REFUSES to run unscoped.</summary>
    [Fact]
    public void The_list_query_demands_its_country()
    {
        var validator = new ListCitiesQueryValidator();

        Assert.False(validator.Validate(new ListCitiesQuery(Guid.Empty)).IsValid);
        Assert.True(validator.Validate(new ListCitiesQuery(Guid.NewGuid())).IsValid);
    }
}
