namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>One entry in a partner's activity timeline. <c>Action</c> is the stable machine-readable code;
/// <c>Description</c> is human text; <c>OccurredOnUtc</c> is when the logged event happened.
/// <para>
/// <c>Actor</c> and <c>CreatedBy</c> answer different questions and both stay: the actor is who did the thing,
/// the stamp is who wrote the row. Here they name the same user — a log row is written by the caller whose
/// transition raised it — which is the same apparent redundancy <c>NoteDto</c> and <c>DocumentDto</c> already
/// carry. <c>Actor</c> is resolved from the stamp and is absent when the row has no attributable writer.
/// </para></summary>
public sealed record PartnerActivityLogDto(
    Guid Id,
    string Action,
    string Description,
    DateTimeOffset OccurredOnUtc,
    UserRefDto? Actor,
    string? CreatedBy);
