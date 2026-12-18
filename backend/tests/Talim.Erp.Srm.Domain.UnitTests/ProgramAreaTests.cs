using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas;
using Talim.Erp.Srm.Domain.Catalogues.ProgramAreas.Aggregates;

namespace Talim.Erp.Srm.Domain.UnitTests;

public class ProgramAreaTests
{
    [Fact]
    public void Create_DefaultsToActive_TrimsName_AndKeepsDescription()
    {
        var area = ProgramArea.Create("  Water Sanitation  ", "  Clean water  ");

        Assert.Equal("Water Sanitation", area.Name);
        Assert.Equal("Clean water", area.Description);
        Assert.True(area.IsActive);
    }

    [Fact]
    public void Create_BlankDescription_BecomesNull()
    {
        var area = ProgramArea.Create("Health", "   ");

        Assert.Null(area.Description);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_MissingName_Throws(string name)
    {
        Assert.ThrowsAny<ArgumentException>(() => ProgramArea.Create(name));
    }

    [Fact]
    public void Update_ReplacesEditableFields()
    {
        var area = ProgramArea.Create("Health", "desc");

        area.Update(" Education ", null, isActive: false);

        Assert.Equal("Education", area.Name);
        Assert.Null(area.Description);
        Assert.False(area.IsActive);
    }

    [Fact]
    public void Deactivate_ThenActivate_TogglesActiveState()
    {
        var area = ProgramArea.Create("Health");

        area.Deactivate();
        Assert.False(area.IsActive);

        area.Activate();
        Assert.True(area.IsActive);
    }
}
