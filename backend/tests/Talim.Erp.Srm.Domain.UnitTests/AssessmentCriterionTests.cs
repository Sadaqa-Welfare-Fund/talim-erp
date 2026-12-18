using Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Aggregates;

namespace Talim.Erp.Srm.Domain.UnitTests;

public class AssessmentCriterionTests
{
    private static readonly Guid PartnerTypeId = Guid.NewGuid();

    [Fact]
    public void Create_DefaultsToActive_AndTrims()
    {
        var criterion = AssessmentCriterion.Create(PartnerTypeId, "  Communication  ");

        Assert.Equal("Communication", criterion.Name);
        Assert.Equal(PartnerTypeId, criterion.PartnerTypeId);
        Assert.True(criterion.IsActive);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_MissingName_Throws(string name)
    {
        Assert.ThrowsAny<ArgumentException>(() => AssessmentCriterion.Create(PartnerTypeId, name));
    }

    [Fact]
    public void Create_MissingPartnerType_Throws()
    {
        Assert.ThrowsAny<ArgumentException>(() => AssessmentCriterion.Create(Guid.Empty, "Communication"));
    }

    [Fact]
    public void Update_ReplacesEditableFields()
    {
        var criterion = AssessmentCriterion.Create(PartnerTypeId, "Communication");

        criterion.Update(" Distribution ", isActive: false);

        Assert.Equal("Distribution", criterion.Name);
        Assert.False(criterion.IsActive);
    }

    /// <summary>The parent link is immutable — update is the only mutator and it does not reach it. Guards the
    /// decision that reparenting a criterion would silently re-scope every rating recorded against it.</summary>
    [Fact]
    public void Update_LeavesPartnerTypeUntouched()
    {
        var criterion = AssessmentCriterion.Create(PartnerTypeId, "Communication");

        criterion.Update("Distribution", isActive: true);

        Assert.Equal(PartnerTypeId, criterion.PartnerTypeId);
    }

    [Fact]
    public void Update_MissingName_Throws()
    {
        var criterion = AssessmentCriterion.Create(PartnerTypeId, "Communication");

        Assert.ThrowsAny<ArgumentException>(() => criterion.Update("  ", isActive: true));
    }
}
