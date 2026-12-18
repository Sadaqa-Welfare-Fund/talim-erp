using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;

namespace Talim.Erp.Srm.Domain.UnitTests;

public class TagTests
{
    [Fact]
    public void Create_DefaultsToActive_AndTrims()
    {
        var tag = Tag.Create("  Follow-up  ");

        Assert.Equal("Follow-up", tag.Name);
        Assert.True(tag.IsActive);
    }

    [Fact]
    public void Create_CanBeBornInactive()
    {
        var tag = Tag.Create("Follow-up", isActive: false);

        Assert.False(tag.IsActive);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_MissingName_Throws(string name)
    {
        Assert.ThrowsAny<ArgumentException>(() => Tag.Create(name));
    }

    [Fact]
    public void Update_ReplacesEditableFields()
    {
        var tag = Tag.Create("Follow-up");

        tag.Update("  Urgent review  ", isActive: false);

        Assert.Equal("Urgent review", tag.Name);
        Assert.False(tag.IsActive);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Update_MissingName_Throws(string name)
    {
        var tag = Tag.Create("Follow-up");

        Assert.ThrowsAny<ArgumentException>(() => tag.Update(name, isActive: true));
    }

    /// <summary>Two explicit operations rather than a toggle: a caller asking for "off" gets "off" whatever the
    /// current state, so a retried request is harmless.</summary>
    [Fact]
    public void DeactivateAndActivate_AreIdempotent()
    {
        var tag = Tag.Create("Follow-up");

        tag.Deactivate();
        tag.Deactivate();
        Assert.False(tag.IsActive);

        tag.Activate();
        tag.Activate();
        Assert.True(tag.IsActive);
    }
}
