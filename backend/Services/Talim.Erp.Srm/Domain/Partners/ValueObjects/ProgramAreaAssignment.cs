using Ardalis.GuardClauses;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Domain.Partners.Enums;

namespace Talim.Erp.Srm.Domain.Partners.ValueObjects;

/// <summary>
/// The value a partner's program-area reference is made of: the referenced program-area id plus the role it
/// plays. It is to program areas what a bare <see cref="Guid"/> is to the country and language references — the
/// aggregate accepts and exposes this, never the join entity behind it. A pair needs a named type only because
/// C# hands you <see cref="Guid"/> for free and not a named pair.
/// </summary>
public sealed class ProgramAreaAssignment : ValueObject
{
    private ProgramAreaAssignment(Guid programAreaId, ProgramAreaRole role)
    {
        ProgramAreaId = programAreaId;
        Role = role;
    }

    public Guid ProgramAreaId { get; }

    public ProgramAreaRole Role { get; }

    public static ProgramAreaAssignment Create(Guid programAreaId, ProgramAreaRole role)
    {
        // An empty id is not a reference: rejecting it here is what keeps it from reaching the join table's
        // foreign key, where it would surface as a database failure rather than a validation error.
        Guard.Against.Default(programAreaId);
        Guard.Against.Null(role);
        return new ProgramAreaAssignment(programAreaId, role);
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return ProgramAreaId;
        yield return Role;
    }
}
