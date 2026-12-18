namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>
/// One global-search hit. <c>excerpt</c> is set for Notes and Documents only (plain text, no markup: the client
/// highlights the query). <c>statusDisplayName</c> is null when the type has no status. <c>parent</c> is the most
/// specific ancestor the caller may read, or null. <c>responsible</c> is null only when the record names nobody.
/// </summary>
public sealed record SearchHitResponse(
    string EntityType,
    Guid EntityId,
    string Title,
    string? Code,
    string? Excerpt,
    string? Status,
    string? StatusDisplayName,
    SearchParentResponse? Parent,
    UserRefResponse? Responsible,
    DateTimeOffset UpdatedOnUtc);
