using Ardalis.GuardClauses;
using Talim.Erp.SharedKernel.Common;

namespace Talim.Erp.Srm.Domain.Catalogues.DocumentTypes.Aggregates;

/// <summary>
/// DocumentType catalogue aggregate — editable reference data classifying what a document <em>is</em> (MoU,
/// Registration Certificate, Identity Document, Report, …). Identified by a unique <see cref="Name"/>
/// (case-insensitive), carries an optional <see cref="Description"/>, and an <see cref="IsActive"/> flag so a
/// retired type stays for historical reference. Audit columns are stamped centrally; name uniqueness is enforced
/// by the application layer and a unique index.
/// <para>
/// Shaped after <c>ProgramArea</c> rather than <c>TaskType</c>, and the description is the reason. Most SRM
/// catalogues are a bare name — this one is curated by someone deciding which of several near-identical labels a
/// file belongs under, and the description is where that guidance lives ("the signed agreement, not the draft").
/// </para>
/// <para>
/// <strong>A document type is a label and nothing more.</strong> Nothing reads it and decides: not which files
/// are acceptable, not how large they may be, not whether they expire, not whether a second document of the same
/// type replaces the first. The legacy schema did read its category and decide — uploading an MoU flipped a
/// partner's compliance state — and that is precisely the conflation <c>Note</c> refused when it pushed rating
/// and category out to <c>PartnerAssessmentRating</c>. Those rules belong to the code that enforces them, or to the aggregate that
/// makes the judgement; a catalogue row an admin can rename at runtime is the wrong place for either.
/// </para>
/// </summary>
public sealed class DocumentType : AuditableEntity, IAggregateRoot
{
    /// <summary>Bounds the <see cref="Name"/> column; the create and update validators refuse a longer name so
    /// it never reaches the database. Slice-local — the max guards this catalogue's own column, not a house rule.</summary>
    public const int MaxNameLength = 120;

    /// <summary>Bounds the optional <see cref="Description"/> column, on the same terms.</summary>
    public const int MaxDescriptionLength = 1000;

    private DocumentType()
    {
    }

    private DocumentType(string name, string? description, bool isActive)
    {
        Id = Guid.NewGuid();
        Name = name;
        Description = description;
        IsActive = isActive;
    }

    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public bool IsActive { get; private set; }

    public static DocumentType Create(string name, string? description = null, bool isActive = true)
    {
        Guard.Against.NullOrWhiteSpace(name);

        return new DocumentType(name.Trim(), Normalize(description), isActive);
    }

    public void Update(string name, string? description, bool isActive)
    {
        Guard.Against.NullOrWhiteSpace(name);

        Name = name.Trim();
        Description = Normalize(description);
        IsActive = isActive;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;

    private static string? Normalize(string? description) =>
        string.IsNullOrWhiteSpace(description) ? null : description.Trim();
}
