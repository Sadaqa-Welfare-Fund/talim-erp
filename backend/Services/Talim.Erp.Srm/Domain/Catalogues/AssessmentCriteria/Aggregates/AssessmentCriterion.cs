using Ardalis.GuardClauses;
using Talim.Erp.SharedKernel.Common;

namespace Talim.Erp.Srm.Domain.Catalogues.AssessmentCriteria.Aggregates;

/// <summary>
/// AssessmentCriterion catalogue aggregate — editable reference data naming one thing a partner of a given
/// type is evaluated on (Communication, Distribution, …). Unlike the other catalogues it is owned by a
/// parent: a criterion is the per-<c>PartnerType</c> evaluation instrument and is meaningless without it, so
/// <see cref="PartnerTypeId"/> is required at creation and never changes. <see cref="Name"/> is unique
/// (case-insensitive) <em>within</em> its partner type rather than globally — two types may each carry a
/// criterion of the same name and they are rated independently. An <see cref="IsActive"/> flag retires a
/// criterion; there is no delete, so a rating recorded against it always resolves. Audit columns are stamped
/// centrally; name uniqueness is enforced by the application layer and a composite unique index.
/// <para>
/// There is deliberately no <c>Activate</c>/<c>Deactivate</c> pair here. The other catalogues define one and
/// nothing in the repository calls it — the active state is set through <see cref="Update"/>, which is the
/// shape the update endpoint actually uses.
/// </para>
/// </summary>
public sealed class AssessmentCriterion : AuditableEntity, IAggregateRoot
{
    /// <summary>Bounds the <see cref="Name"/> column; the create and update validators refuse a longer name so
    /// it never reaches the database. Slice-local — the max guards this catalogue's own column, not a house rule.</summary>
    public const int MaxNameLength = 120;

    private AssessmentCriterion()
    {
    }

    private AssessmentCriterion(Guid partnerTypeId, string name, bool isActive)
    {
        Id = Guid.NewGuid();
        PartnerTypeId = partnerTypeId;
        Name = name;
        IsActive = isActive;
    }

    /// <summary>The partner type this criterion evaluates (FK to the PartnerTypes catalogue). Required, and
    /// immutable by design: <see cref="Update"/> does not touch it and no setter exposes it. Reparenting a
    /// criterion would silently re-scope every rating already recorded against it — a partner assessed on an
    /// NGO criterion would end up holding a rating against another type's criterion. Recreating under the
    /// correct type and retiring the original is the supported path.</summary>
    public Guid PartnerTypeId { get; private set; }

    public string Name { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }

    public static AssessmentCriterion Create(Guid partnerTypeId, string name, bool isActive = true)
    {
        Guard.Against.Default(partnerTypeId);
        Guard.Against.NullOrWhiteSpace(name);

        return new AssessmentCriterion(partnerTypeId, name.Trim(), isActive);
    }

    /// <summary>Full-replaces the editable fields. <see cref="PartnerTypeId"/> is not among them.</summary>
    public void Update(string name, bool isActive)
    {
        Guard.Against.NullOrWhiteSpace(name);

        Name = name.Trim();
        IsActive = isActive;
    }
}
