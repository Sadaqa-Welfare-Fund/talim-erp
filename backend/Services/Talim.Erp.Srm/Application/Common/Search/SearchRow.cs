namespace Talim.Erp.Srm.Application.Common.Search;

/// <summary>One <c>SearchDocuments</c> row as the read side returns it: ids and plain columns, never labels (names
/// are resolved by the handler for the returned page only). Only what a hit is built from is carried: norms,
/// filter-only columns (type, priority, flags, due, created) and filter arrays stay in the database.</summary>
public sealed record SearchRow(
    SrmModule Type,
    Guid EntityId,
    string Title,
    string? Code,
    string? Body,
    string? Status,
    Guid? ResponsibleUserId,
    Guid? PartnerId,
    Guid? CampaignId,
    Guid? ProjectId,
    Guid? ContactId,
    Guid? TaskId,
    DateTimeOffset UpdatedOnUtc);
