using Talim.Erp.Srm.Application.Features.Catalogues.CampaignTypes.Commands.CreateCampaignTypes;
using Talim.Erp.Srm.Application.Features.Catalogues.CampaignTypes.Commands.UpdateCampaignType;

namespace Talim.Erp.Srm.Application.UnitTests;

// Stateless input rules for the CampaignType catalogue: name + 3-letter code (per item), id required on update.
// Uniqueness and existence are stateful — the handler owns those.
public class CampaignTypeValidatorTests
{
    private readonly CreateCampaignTypesCommandValidator _create = new();
    private readonly UpdateCampaignTypeCommandValidator _update = new();

    private static CampaignTypeInput Input(string name = "Fundraising", string code = "FUN") => new(name, code);

    [Fact]
    public void Create_Valid_Passes()
    {
        var result = _create.Validate(new CreateCampaignTypesCommand([Input("Fundraising", "FUN"), Input("Awareness", "AWR")]));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Create_EmptyList_Fails()
    {
        var result = _create.Validate(new CreateCampaignTypesCommand([]));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateCampaignTypesCommand.Types));
    }

    [Fact]
    public void Create_ItemMissingName_Fails()
    {
        var result = _create.Validate(new CreateCampaignTypesCommand([Input(), Input(name: "   ")]));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Create_NameTooLong_Fails()
    {
        var result = _create.Validate(new CreateCampaignTypesCommand([Input(name: new string('x', 201))]));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Create_CodeNotThreeLetters_Fails()
    {
        var result = _create.Validate(new CreateCampaignTypesCommand([Input(code: "RA")]));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void Update_Valid_Passes()
    {
        var result = _update.Validate(new UpdateCampaignTypeCommand(Guid.NewGuid(), "Fundraising", "FUN", true));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Update_EmptyId_Fails()
    {
        var result = _update.Validate(new UpdateCampaignTypeCommand(Guid.Empty, "Fundraising", "FUN", true));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateCampaignTypeCommand.Id));
    }

    [Fact]
    public void Update_MissingName_Fails()
    {
        var result = _update.Validate(new UpdateCampaignTypeCommand(Guid.NewGuid(), "", "FUN", true));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateCampaignTypeCommand.Name));
    }

    [Fact]
    public void Update_BadCode_Fails()
    {
        var result = _update.Validate(new UpdateCampaignTypeCommand(Guid.NewGuid(), "Fundraising", "F1", true));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateCampaignTypeCommand.Code));
    }
}
