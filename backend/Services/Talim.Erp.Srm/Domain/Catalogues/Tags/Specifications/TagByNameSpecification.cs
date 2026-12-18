using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Catalogues.Tags.Aggregates;

namespace Talim.Erp.Srm.Domain.Catalogues.Tags.Specifications;

/// <summary>Finds a tag by name (case-insensitive) for the unique-name check on update.</summary>
public sealed class TagByNameSpecification : Specification<Tag>
{
    public TagByNameSpecification(string name)
    {
        var normalized = (name ?? string.Empty).Trim().ToLower();
        Query.Where(t => t.Name.ToLower() == normalized);
    }
}
