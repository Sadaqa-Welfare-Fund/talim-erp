using Ardalis.Result;
using Ardalis.Specification;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Application.Features.Partners.Commands.CreatePartner;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Application.UnitTests;

// Stateless input validation (format, catalogue membership) now lives in
// CreatePartnerCommandValidator — see CreatePartnerCommandValidatorTests. The handler assumes a
// validated command and only resolves + constructs, so these tests cover the happy path and the
// aggregate invariant that survives construction.
public class CreatePartnerCommandHandlerTests
{
    private readonly Mock<IPartnerRepository> _repository = new();
    private readonly Mock<ICountryRepository> _countries = new();
    private readonly Mock<ICityRepository> _cities = new();
    private readonly Mock<ILanguageRepository> _languages = new();
    private readonly Mock<IProgramAreaRepository> _programAreas = new();
    private readonly Mock<IPartnerTypeRepository> _partnerTypes = new();
    private readonly Mock<IRedFlagRepository> _redFlags = new();

    public CreatePartnerCommandHandlerTests()
    {
        // The address country id and partner type id reference catalogues; make the existence checks pass.
        _countries.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _cities.Setup(r => r.ExistsInCountryAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _languages.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _programAreas.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _partnerTypes.Setup(r => r.ExistsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _redFlags.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
    }

    private CreatePartnerCommandHandler CreateHandler() =>
        new(_repository.Object, _countries.Object, _cities.Object, _programAreas.Object, _partnerTypes.Object,
            _redFlags.Object, TimeProvider.System, PartnerTestData.NameResolver().Object,
            new Mock<ITagRepository>().Object);

    private void SetupAdd() =>
        _repository
            .Setup(r => r.AddAsync(It.IsAny<PartnerAggregate>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PartnerAggregate p, CancellationToken _) => p);

    [Fact]
    public async Task Handle_MinimalCore_PersistsWithNoPhoneAndNoAddress()
    {
        SetupAdd();

        var result = await CreateHandler().Handle(
            PartnerTestData.ValidCreateCommand() with
            {
                Phone = null,
                AddressLine1 = null,
                AddressLine2 = null,
                AddressCityId = null,
                AddressState = null,
                AddressPostalCode = null,
                AddressCountryId = null,
            },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.Phone);
        Assert.Null(result.Value.Address);
        _repository.Verify(r => r.AddAsync(It.IsAny<PartnerAggregate>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_DuplicateName_ReturnsInvalidOnTheName()
    {
        // The lookup is set up to find somebody else with this name; nothing about that partner matters
        // beyond its existence.
        _repository
            .Setup(r => r.FirstOrDefaultAsync(It.IsAny<ISpecification<PartnerAggregate>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PartnerTestData.ValidPartner("acme relief"));

        var result = await CreateHandler().Handle(
            PartnerTestData.ValidCreateCommand("Acme Relief"), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == nameof(CreatePartnerCommand.Name));
        _repository.Verify(r => r.AddAsync(It.IsAny<PartnerAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_NameIsCheckedBeforeTheCatalogueReferences()
    {
        // A duplicate name AND a country that does not exist. The name must win: it is the field the user can
        // see, and it is the likelier mistake.
        _countries.Setup(r => r.AllExistAsync(It.IsAny<IEnumerable<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        _repository
            .Setup(r => r.FirstOrDefaultAsync(It.IsAny<ISpecification<PartnerAggregate>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(PartnerTestData.ValidPartner("acme relief"));

        var result = await CreateHandler().Handle(
            PartnerTestData.ValidCreateCommand("Acme Relief"), CancellationToken.None);

        Assert.Contains(result.ValidationErrors, e => e.Identifier == nameof(CreatePartnerCommand.Name));
        Assert.DoesNotContain(result.ValidationErrors, e => e.Identifier == nameof(CreatePartnerCommand.CountryIds));
    }

    [Fact]
    public async Task Handle_ValidCommand_PersistsAndReturnsDto()
    {
        SetupAdd();
        var handler = CreateHandler();

        var result = await handler.Handle(PartnerTestData.ValidCreateCommand(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Acme Relief", result.Value.Name);
        Assert.Equal(PartnerTestData.DefaultPartnerTypeId.ToString(), result.Value.PartnerType.Id);
        Assert.Equal("Draft", result.Value.Status.Id);
        _repository.Verify(r => r.AddAsync(It.IsAny<PartnerAggregate>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_ValidCommand_BornUnassessed()
    {
        // The command no longer carries a risk level at all. A partner is born Unassessed and only a rating
        // moves it — the silent default to Low is what this change removed.
        SetupAdd();
        var handler = CreateHandler();

        var result = await handler.Handle(PartnerTestData.ValidCreateCommand(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Unassessed", result.Value.RiskLevel.Id);
    }

    [Fact]
    public async Task Handle_WithActiveStatus_BornActive()
    {
        SetupAdd();
        var handler = CreateHandler();

        var result = await handler.Handle(
            PartnerTestData.ValidCreateCommand(status: "Active"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("Active", result.Value.Status.Id);
    }

    [Fact]
    public async Task Handle_TwoOfficialBankAccounts_KeepsOneOfficialInDto()
    {
        SetupAdd();
        var handler = CreateHandler();

        var result = await handler.Handle(
            PartnerTestData.ValidCreateCommand("Acme") with
            {
                BankAccounts = new[]
                {
                    new CreatePartnerBankAccountInput("111", "Acme", "NAB", null, null, null, null, "AUD", true),
                    new CreatePartnerBankAccountInput("222", "Acme", "CBA", null, null, null, null, "AUD", true),
                },
            },
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.BankAccounts, a => a.IsOfficial);
    }
}
