using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.Tags.Specifications;

/// <summary>Loads the tags whose ids are in the given set — so a write that attaches tags to a record can
/// verify every referenced tag id exists in one lookup.</summary>
public sealed class TagsByIdsSpecification : Specification<Tag>
{
    public TagsByIdsSpecification(IEnumerable<Guid> ids)
    {
        var set = ids.Distinct().ToHashSet();
        Query.Where(t => set.Contains(t.Id));
    }
}
