using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Aggregates;

namespace Talim.Erp.Srm.Domain.UnitTests;

public class PartnerTypeTests
{
    [Fact]
    public void Create_DefaultsToActive_AndTrims()
    {
        var type = PartnerType.Create("  NGO  ");

        Assert.Equal("NGO", type.Name);
        Assert.True(type.IsActive);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_MissingName_Throws(string name)
    {
        Assert.ThrowsAny<ArgumentException>(() => PartnerType.Create(name));
    }

    [Fact]
    public void Update_ReplacesEditableFields()
    {
        var type = PartnerType.Create("NGO");

        type.Update(" Government Agency ", isActive: false);

        Assert.Equal("Government Agency", type.Name);
        Assert.False(type.IsActive);
    }

    [Fact]
    public void Deactivate_ThenActivate_TogglesActiveState()
    {
        var type = PartnerType.Create("NGO");

        type.Deactivate();
        Assert.False(type.IsActive);

        type.Activate();
        Assert.True(type.IsActive);
    }
}
