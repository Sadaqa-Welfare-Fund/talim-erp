using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Aggregates;

namespace Talim.Erp.Srm.Domain.UnitTests;

public class CampaignTypeTests
{
    [Fact]
    public void Create_DefaultsToActive_AndTrims()
    {
        var type = CampaignType.Create("  Fundraising  ", TestCatalogueCode.Next());

        Assert.Equal("Fundraising", type.Name);
        Assert.True(type.IsActive);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_MissingName_Throws(string name)
    {
        Assert.ThrowsAny<ArgumentException>(() => CampaignType.Create(name, TestCatalogueCode.Next()));
    }

    [Fact]
    public void Update_ReplacesEditableFields()
    {
        var type = CampaignType.Create("Fundraising", TestCatalogueCode.Next());

        type.Update(" Emergency Relief ", TestCatalogueCode.Next(), isActive: false);

        Assert.Equal("Emergency Relief", type.Name);
        Assert.False(type.IsActive);
    }

    [Fact]
    public void Deactivate_ThenActivate_TogglesActiveState()
    {
        var type = CampaignType.Create("Fundraising", TestCatalogueCode.Next());

        type.Deactivate();
        Assert.False(type.IsActive);

        type.Activate();
        Assert.True(type.IsActive);
    }
}
