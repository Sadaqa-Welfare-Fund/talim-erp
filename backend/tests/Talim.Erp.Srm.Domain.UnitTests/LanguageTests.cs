using Talim.Erp.Srm.Domain.Catalogues.Languages;
using Talim.Erp.Srm.Domain.Catalogues.Languages.Aggregates;

namespace Talim.Erp.Srm.Domain.UnitTests;

public class LanguageTests
{
    [Fact]
    public void Create_DefaultsToActive_AndTrims()
    {
        var language = Language.Create("  English  ");

        Assert.Equal("English", language.Name);
        Assert.True(language.IsActive);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_MissingName_Throws(string name)
    {
        Assert.ThrowsAny<ArgumentException>(() => Language.Create(name));
    }

    [Fact]
    public void Update_ReplacesEditableFields()
    {
        var language = Language.Create("English");

        language.Update(" Arabic ", isActive: false);

        Assert.Equal("Arabic", language.Name);
        Assert.False(language.IsActive);
    }

    [Fact]
    public void Deactivate_ThenActivate_TogglesActiveState()
    {
        var language = Language.Create("English");

        language.Deactivate();
        Assert.False(language.IsActive);

        language.Activate();
        Assert.True(language.IsActive);
    }
}
