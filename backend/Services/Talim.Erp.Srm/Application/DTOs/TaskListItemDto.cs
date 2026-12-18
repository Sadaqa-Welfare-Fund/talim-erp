namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>A task as a list row shows it — the same fields as the full read, minus the block and cancellation
/// paperwork.
/// <para>
/// The description is carried in full. Leaving it out would have saved nothing: the list specification takes no
/// projection, so EF materialises the whole entity and the column is already in the result set — dropping it in
/// the mapper only withheld bytes the query had already paid for. The legacy table renders it truncated under
/// the title, and truncating in CSS is the client's business, not the server's.
/// </para>
/// The owner reference is a scalar column, so naming it joins nothing; the tags cost the list one collection
/// include, which is the price of rendering them as chips without a second call. The blocked flag is here but
/// its reason, actor and timestamp are not — a row shows that the work is stuck, and the paperwork is one click
/// away.</summary>
public sealed record TaskListItemDto(
    Guid Id,
    string Title,
    string? Description,
    DateTimeOffset DueAt,
    CatalogueRefDto TaskType,
    CatalogueRefDto Priority,
    CatalogueRefDto Status,
    UserRefDto Assignee,
    bool IsOverdue,
    bool IsBlocked,
    PartnerRefDto? Partner,
    CampaignRefDto? Campaign,
    ProjectRefDto? Project,
    ContactRefDto? Contact,
    IReadOnlyCollection<CatalogueRefDto> Tags,
    DateTimeOffset CreatedOnUtc);
