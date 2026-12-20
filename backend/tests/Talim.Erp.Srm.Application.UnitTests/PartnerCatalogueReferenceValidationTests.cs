using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Partners.Commands.CreatePartner;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// Pins the observable properties of the catalogue-existence check now that it is spread across the four
/// catalogue repositories instead of one shared helper: the fixed order and first-failure-wins reporting,
/// the address country resolving in the Countries lookup, and empty ids being skipped rather than rejected.
/// These are the scenarios under "Catalogue membership validated against the database".
/// </summary>
public class PartnerCatalogueReferenceValidationTests
{
    private readonly Mock<IPartnerRepository> _repository = new();
    private readonly Mock<ICountryRepository> _countries = new();
    private readonly Mock<ICityRepository> _cities = new();
    private readonly Mock<IProgramAreaRepository> _programAreas = new();
    private readonly Mock<IPartnerTypeRepository> _partnerTypes = new();
    private readonly Mock<IRedFlagRepository> _redFlags = new();

    public PartnerCatalogueReferenceValidationTests()
    {
        // Everything resolves by default; each test breaks exactly the catalogue it is about.
        _countries.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _cities.Setup(r => r.ExistsInCountryAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _programAreas.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _partnerTypes.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _redFlags.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _repository.Setup(r => r.AddAsync(It.IsAny<PartnerAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PartnerAggregate p, CancellationToken _) => p);
    }

    private CreatePartnerCommandHandler CreateHandler() =>
        new(_repository.Object, _countries.Object, _cities.Object, _programAreas.Object,
            _partnerTypes.Object, _redFlags.Object, TimeProvider.System, PartnerTestData.NameResolver().Object,
            new Mock<ITagRepository>().Object);

    /// <summary>This pair used to be country-then-language. Languages left the write surface entirely — a
    /// partner's languages are derived from its active contacts — so the same property is pinned against the
    /// pair that remains.</summary>
    [Fact]
    public async Task Unknown_country_and_program_area_reports_only_the_country()
    {
        _countries.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _programAreas.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await CreateHandler().Handle(
            PartnerTestData.ValidCreateCommand() with
            {
                CountryIds = new[] { Guid.NewGuid() },
                ServedProgramAreaIds = new[] { Guid.NewGuid() },
            },
            CancellationToken.None);

        // Countries are checked before program areas and the check stops at the first failure.
        var error = Assert.Single(result.ValidationErrors);
        Assert.Equal("CountryIds", error.Identifier);
    }

    [Fact]
    public async Task Unknown_partner_type_reports_before_any_other_catalogue()
    {
        _partnerTypes.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _countries.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await CreateHandler().Handle(
            PartnerTestData.ValidCreateCommand() with { CountryIds = new[] { Guid.NewGuid() } },
            CancellationToken.None);

        var error = Assert.Single(result.ValidationErrors);
        Assert.Equal("PartnerTypeId", error.Identifier);
    }

    [Fact]
    public async Task Unknown_red_flag_is_reported_as_RedFlagIds()
    {
        _redFlags.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await CreateHandler().Handle(
            PartnerTestData.ValidCreateCommand() with { RedFlagIds = new[] { Guid.NewGuid() } },
            CancellationToken.None);

        var error = Assert.Single(result.ValidationErrors);
        Assert.Equal("RedFlagIds", error.Identifier);
    }

    [Fact]
    public async Task Red_flags_are_checked_last()
    {
        // Fail only a non-empty set. A blanket false would also fail the empty ServedProgramAreaIds, which the
        // real repository answers true for (an empty set is vacuously satisfied) — and the handler asks that
        // question to decide which field to blame.
        _programAreas.Setup(r => r.AllExistAsync(It.Is<IEnumerable<Guid>>(ids => ids.Any()), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _redFlags.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await CreateHandler().Handle(
            PartnerTestData.ValidCreateCommand() with
            {
                ProgramAreaJudgements = new[] { new CreatePartnerProgramAreaInput(Guid.NewGuid(), "RecommendedFor") },
                RedFlagIds = new[] { Guid.NewGuid() },
            },
            CancellationToken.None);

        // Red flags append to the end of the fixed order, so the program area fails first and wins.
        var error = Assert.Single(result.ValidationErrors);
        Assert.Equal("ProgramAreaJudgements", error.Identifier);
        _redFlags.Verify(
            r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Unknown_id_reports_the_field_it_came_from()
    {
        // Both fields resolve against the ProgramAreas catalogue in one lookup, so on failure the handler has to
        // work out which of the two carried the unknown id — reporting a field the caller never sent would be a
        // lie. Only a non-empty set fails, mirroring the real repository.
        _programAreas.Setup(r => r.AllExistAsync(It.Is<IEnumerable<Guid>>(ids => ids.Any()), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var fromJudgements = await CreateHandler().Handle(
            PartnerTestData.ValidCreateCommand() with
            {
                ProgramAreaJudgements = new[] { new CreatePartnerProgramAreaInput(Guid.NewGuid(), "RecommendedFor") },
            },
            CancellationToken.None);

        Assert.Equal("ProgramAreaJudgements", Assert.Single(fromJudgements.ValidationErrors).Identifier);

        var fromServed = await CreateHandler().Handle(
            PartnerTestData.ValidCreateCommand() with { ServedProgramAreaIds = new[] { Guid.NewGuid() } },
            CancellationToken.None);

        Assert.Equal("ServedProgramAreaIds", Assert.Single(fromServed.ValidationErrors).Identifier);
    }

    [Fact]
    public async Task Unknown_address_country_is_reported_as_CountryIds()
    {
        _countries.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        // No operating countries at all — the only country in play is the address's.
        var result = await CreateHandler().Handle(
            PartnerTestData.ValidCreateCommand() with { CountryIds = null },
            CancellationToken.None);

        var error = Assert.Single(result.ValidationErrors);
        Assert.Equal("CountryIds", error.Identifier);
    }

    [Fact]
    public async Task Address_country_is_resolved_in_the_same_lookup_as_the_operating_countries()
    {
        IEnumerable<Guid>? queried = null;
        _countries.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .Callback((IEnumerable<Guid> ids, CancellationToken _) => queried = ids.ToList())
            .ReturnsAsync(true);

        var operating = Guid.NewGuid();
        await CreateHandler().Handle(
            PartnerTestData.ValidCreateCommand() with { CountryIds = new[] { operating } },
            CancellationToken.None);

        _countries.Verify(
            r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()), Times.Once);
        Assert.NotNull(queried);
        Assert.Contains(operating, queried!);
        Assert.Contains(PartnerTestData.DefaultCountryId, queried!);
    }

    [Fact]
    public async Task Empty_ids_are_skipped_and_raise_no_existence_error()
    {
        var result = await CreateHandler().Handle(
            PartnerTestData.ValidCreateCommand() with
            {
                CountryIds = new[] { Guid.Empty },
                ProgramAreaJudgements = Array.Empty<CreatePartnerProgramAreaInput>(),
            },
            CancellationToken.None);

        Assert.True(result.IsSuccess);

        // Guid.Empty never reaches a catalogue: program areas had nothing to resolve at all, and
        // the Countries lookup carries only the address country. "Required" is the validator's job.
        _programAreas.Verify(
            r => r.AllExistAsync(It.Is<IEnumerable<Guid>>(ids => !ids.Any()), It.IsAny<CancellationToken>()),
            Times.Once);
        _countries.Verify(
            r => r.AllExistAsync(It.Is<IEnumerable<Guid>>(ids => !ids.Contains(Guid.Empty)), It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
