using Talim.Erp.Srm.Domain.Catalogues.RedFlags;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags.Aggregates;

namespace Talim.Erp.Srm.Domain.UnitTests;

public class RedFlagTests
{
    [Fact]
    public void Create_DefaultsToActive_AndTrims()
    {
        var flag = RedFlag.Create("  Compliance Issue  ");

        Assert.Equal("Compliance Issue", flag.Name);
        Assert.True(flag.IsActive);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_MissingName_Throws(string name)
    {
        Assert.ThrowsAny<ArgumentException>(() => RedFlag.Create(name));
    }

    [Fact]
    public void Update_ReplacesEditableFields()
    {
        var flag = RedFlag.Create("Compliance Issue");

        flag.Update(" Financial Irregularity ", isActive: false);

        Assert.Equal("Financial Irregularity", flag.Name);
        Assert.False(flag.IsActive);
    }

    [Fact]
    public void Deactivate_ThenActivate_TogglesActiveState()
    {
        var flag = RedFlag.Create("Compliance Issue");

        flag.Deactivate();
        Assert.False(flag.IsActive);

        flag.Activate();
        Assert.True(flag.IsActive);
    }
}
