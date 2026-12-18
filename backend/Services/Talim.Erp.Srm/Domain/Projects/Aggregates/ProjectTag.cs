using Talim.Erp.Srm.Domain.Common.Tags;

namespace Talim.Erp.Srm.Domain.Projects.Aggregates;

/// <summary>
/// A project ↔ tag reference — a link child entity of the Project aggregate carrying only the tag's id
/// (reference-by-id; Project never navigates into the Tag aggregate). Persisted in its own join table with an
/// FK to the Tags table. The shape is shared through <see cref="TagLink"/>.
/// </summary>
public sealed class ProjectTag : TagLink
{
    private ProjectTag()
    {
    }

    public ProjectTag(Guid tagId)
        : base(tagId)
    {
    }
}
