namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>A document attached to a note, as the note read carries it: enough to draw a chip (title, format
/// icon, size) and to download it, without a second request. The type travels as { id, name }.</summary>
public sealed record NoteAttachmentDto(
    Guid Id,
    string Title,
    string OriginalFileName,
    string ContentType,
    long SizeBytes,
    CatalogueRefDto DocumentType);
