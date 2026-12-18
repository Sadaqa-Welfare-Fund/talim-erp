using Talim.Erp.Srm.Domain.Catalogues.TaskTypes.Aggregates;

namespace Talim.Erp.Srm.Domain.UnitTests;

public class TaskTypeTests
{
    [Fact]
    public void Create_DefaultsToActive_AndTrims()
    {
        var type = TaskType.Create("  Call  ");

        Assert.Equal("Call", type.Name);
        Assert.True(type.IsActive);
    }

    [Fact]
    public void Create_CanBeBornInactive()
    {
        var type = TaskType.Create("Review", isActive: false);

        Assert.False(type.IsActive);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_MissingName_Throws(string name)
    {
        Assert.ThrowsAny<ArgumentException>(() => TaskType.Create(name));
    }

    [Fact]
    public void Update_ReplacesEditableFields()
    {
        var type = TaskType.Create("Call");

        type.Update("  Meeting  ", isActive: false);

        Assert.Equal("Meeting", type.Name);
        Assert.False(type.IsActive);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Update_MissingName_Throws(string name)
    {
        var type = TaskType.Create("Call");

        Assert.ThrowsAny<ArgumentException>(() => type.Update(name, isActive: true));
    }

    /// <summary>Two explicit operations rather than a toggle: a caller asking for "off" gets "off" whatever the
    /// current state, so a retried request is harmless.</summary>
    [Fact]
    public void DeactivateAndActivate_AreIdempotent()
    {
        var type = TaskType.Create("Call");

        type.Deactivate();
        type.Deactivate();
        Assert.False(type.IsActive);

        type.Activate();
        type.Activate();
        Assert.True(type.IsActive);
    }
}
