using Ardalis.Result;
using Ardalis.Specification;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.Features.Catalogues.CampaignTypes.Commands.CreateCampaignTypes;
using Talim.Erp.Srm.Application.Features.Catalogues.CampaignTypes.Commands.UpdateCampaignType;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Specifications;

namespace Talim.Erp.Srm.Application.UnitTests;

/// <summary>
/// The CampaignType catalogue's write side: bulk create is idempotent (existing names and in-payload duplicates
/// are skipped) and rejects a code that collides with a different type; update keeps name and code unique.
/// </summary>
public class CampaignTypeCatalogueHandlerTests
{
    private readonly Mock<ICampaignTypeRepository> _repository = new();

    public CampaignTypeCatalogueHandlerTests()
    {
        // By default: no existing rows for either the name or the code lookup.
        SetupByNames();
        SetupByCodes();
    }

    private CreateCampaignTypesCommandHandler CreateHandler() => new(_repository.Object);

    private static CampaignTypeInput Input(string name, string code) => new(name, code);

    private void SetupByNames(params CampaignType[] existing) =>
        _repository
            .Setup(r => r.ListAsync(It.IsAny<CampaignTypesByNamesSpecification>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing.ToList());

    private void SetupByCodes(params CampaignType[] existing) =>
        _repository
            .Setup(r => r.ListAsync(It.IsAny<CampaignTypesByCodesSpecification>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing.ToList());

    private List<CampaignType> CaptureInserted()
    {
        var inserted = new List<CampaignType>();
        _repository
            .Setup(r => r.AddRangeAsync(It.IsAny<IEnumerable<CampaignType>>(), It.IsAny<CancellationToken>()))
            .Callback((IEnumerable<CampaignType> types, CancellationToken _) => inserted.AddRange(types))
            .ReturnsAsync((IEnumerable<CampaignType> types, CancellationToken _) => types);
        return inserted;
    }

    [Fact]
    public async Task Create_PersistsNewTypes()
    {
        var inserted = CaptureInserted();

        var result = await CreateHandler().Handle(
            new CreateCampaignTypesCommand([Input("Fundraising", "FUN"), Input("Emergency Relief", "EMR")]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(["Fundraising", "Emergency Relief"], inserted.Select(t => t.Name));
        Assert.Equal(["FUN", "EMR"], inserted.Select(t => t.Code));
        Assert.All(inserted, t => Assert.True(t.IsActive));
    }

    [Fact]
    public async Task Create_SkipsExistingNames_CaseInsensitively()
    {
        SetupByNames(CampaignType.Create("Fundraising", "FUN"));
        var inserted = CaptureInserted();

        var result = await CreateHandler().Handle(
            new CreateCampaignTypesCommand([Input("FUNDRAISING", "FUN"), Input("Awareness", "AWR")]),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(["Awareness"], inserted.Select(t => t.Name));
    }

    [Fact]
    public async Task Create_CollapsesDuplicateNamesWithinTheRequest()
    {
        var inserted = CaptureInserted();

        await CreateHandler().Handle(
            new CreateCampaignTypesCommand([Input("Awareness", "AWR"), Input("awareness", "AW2")]),
            CancellationToken.None);

        Assert.Single(inserted);
    }

    [Fact]
    public async Task Create_CollidingCodeInRequest_ReturnsInvalid()
    {
        var result = await CreateHandler().Handle(
            new CreateCampaignTypesCommand([Input("Fundraising", "DUP"), Input("Awareness", "DUP")]),
            CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
    }

    [Fact]
    public async Task Create_CodeOwnedByExistingType_ReturnsInvalid()
    {
        SetupByCodes(CampaignType.Create("Other", "FUN"));

        var result = await CreateHandler().Handle(
            new CreateCampaignTypesCommand([Input("Fundraising", "FUN")]), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
    }

    [Fact]
    public async Task Update_UnknownId_ReturnsNotFound()
    {
        _repository.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((CampaignType?)null);

        var result = await new UpdateCampaignTypeCommandHandler(_repository.Object).Handle(
            new UpdateCampaignTypeCommand(Guid.NewGuid(), "Awareness", "AWR", true), CancellationToken.None);

        Assert.Equal(ResultStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task Update_NameTakenByAnotherType_ReturnsInvalid()
    {
        var target = CampaignType.Create("Fundraising", "FUN");
        var other = CampaignType.Create("Awareness", "AWR");
        _repository.Setup(r => r.GetByIdAsync(target.Id, It.IsAny<CancellationToken>())).ReturnsAsync(target);
        _repository.Setup(r => r.FirstOrDefaultAsync(It.IsAny<ISpecification<CampaignType>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(other);

        var result = await new UpdateCampaignTypeCommandHandler(_repository.Object).Handle(
            new UpdateCampaignTypeCommand(target.Id, "Awareness", "AWR", true), CancellationToken.None);

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Contains(result.ValidationErrors, e => e.Identifier == "Name");
    }

    [Fact]
    public async Task Update_SameTypeKeepingItsOwnNameAndCode_Succeeds()
    {
        var target = CampaignType.Create("Fundraising", "FUN");
        _repository.Setup(r => r.GetByIdAsync(target.Id, It.IsAny<CancellationToken>())).ReturnsAsync(target);
        // The name lookup finds the very type being updated — not a collision. The code lookup finds only itself.
        _repository.Setup(r => r.FirstOrDefaultAsync(It.IsAny<ISpecification<CampaignType>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(target);
        SetupByCodes(target);

        var result = await new UpdateCampaignTypeCommandHandler(_repository.Object).Handle(
            new UpdateCampaignTypeCommand(target.Id, "Fundraising", "FUN", false), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value.IsActive);
    }
}
