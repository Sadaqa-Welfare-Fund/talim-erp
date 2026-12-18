using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Domain.Partners.ValueObjects;

namespace Talim.Erp.Srm.Domain.UnitTests;

/// <summary>
/// The value a program-area reference is made of. It is the pair-analogue of the bare <see cref="Guid"/> the
/// country and language references use — and being a named type is what lets it carry an invariant a raw
/// <see cref="Guid"/> in a list cannot: an empty id is not a reference.
/// </summary>
public class ProgramAreaAssignmentTests
{
    [Fact]
    public void Create_rejects_an_empty_program_area_id()
    {
        // Without this guard the empty id reaches the join table's foreign key and fails at insert.
        Assert.ThrowsAny<ArgumentException>(
            () => ProgramAreaAssignment.Create(Guid.Empty, ProgramAreaRole.Serves));
    }

    [Fact]
    public void Create_rejects_a_null_role()
    {
        Assert.ThrowsAny<ArgumentException>(() => ProgramAreaAssignment.Create(Guid.NewGuid(), null!));
    }

    [Fact]
    public void Create_carries_the_pair()
    {
        var programAreaId = Guid.NewGuid();

        var assignment = ProgramAreaAssignment.Create(programAreaId, ProgramAreaRole.CautionFor);

        Assert.Equal(programAreaId, assignment.ProgramAreaId);
        Assert.Equal(ProgramAreaRole.CautionFor, assignment.Role);
    }

    [Fact]
    public void Equality_is_by_components()
    {
        var programAreaId = Guid.NewGuid();

        var a = ProgramAreaAssignment.Create(programAreaId, ProgramAreaRole.Serves);
        var b = ProgramAreaAssignment.Create(programAreaId, ProgramAreaRole.Serves);
        var differentRole = ProgramAreaAssignment.Create(programAreaId, ProgramAreaRole.AvoidFor);
        var differentArea = ProgramAreaAssignment.Create(Guid.NewGuid(), ProgramAreaRole.Serves);

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, differentRole);
        Assert.NotEqual(a, differentArea);
    }
}
