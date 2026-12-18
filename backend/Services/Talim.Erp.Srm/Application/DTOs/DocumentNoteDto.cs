namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>A note a document is attached to, as the document read carries it: who wrote it, when, what it says
/// and its tags — enough for the Notes column and the "On notes" accordion without a second request.</summary>
public sealed record DocumentNoteDto(
    Guid Id,
    string Body,
    UserRefDto Author,
    DateTimeOffset CreatedOnUtc,
    IReadOnlyCollection<CatalogueRefDto> Tags);
