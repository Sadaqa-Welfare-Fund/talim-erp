using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.Tags.Specifications;

/// <summary>Ordered list of tags, optionally filtered to active only. Read-only projection.</summary>
public sealed class TagsListSpecification : Specification<Tag>
{
    public TagsListSpecification(bool? activeOnly)
    {
        if (activeOnly == true)
        {
            Query.Where(t => t.IsActive);
        }

        Query
            .OrderBy(t => t.Name)
            .AsNoTracking();
    }
}
