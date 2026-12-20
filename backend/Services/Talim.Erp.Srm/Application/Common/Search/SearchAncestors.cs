namespace Talim.Erp.Srm.Application.Common.Search;

/// <summary>The owner columns of one Task, Project or Contact (only the ones its table has are non-null:
/// a Project carries Partner + Campaign, a Contact carries Partner, a Task any one of the four).</summary>
public sealed record SearchOwnerLinks(Guid Id, Guid? PartnerId, Guid? CampaignId, Guid? ProjectId, Guid? ContactId);

/// <summary>
/// The owner links needed to walk a page's §3.3 parent chains, keyed by id. A page row's direct owner is already on
/// the row; these dictionaries supply the next hops: <see cref="Tasks"/> for the Notes/Documents owned by a task,
/// <see cref="Projects"/> and <see cref="Contacts"/> for every project/contact a row or one of those tasks points at.
/// An id absent from its dictionary is an owner that no longer exists (or is soft-deleted): the chain stops there.
/// </summary>
public sealed record SearchAncestors(
    IReadOnlyDictionary<Guid, SearchOwnerLinks> Tasks,
    IReadOnlyDictionary<Guid, SearchOwnerLinks> Projects,
    IReadOnlyDictionary<Guid, SearchOwnerLinks> Contacts)
{
    public static SearchAncestors Empty { get; } = new(
        new Dictionary<Guid, SearchOwnerLinks>(),
        new Dictionary<Guid, SearchOwnerLinks>(),
        new Dictionary<Guid, SearchOwnerLinks>());
}
