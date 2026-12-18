namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>
/// Wire shape of one recorded rating.
/// <para>
/// <see cref="Criterion"/> and <see cref="RatedBy"/> are carried as `{ id, name }`, the shape every reference
/// in this module uses, so a row renders without a second call. Neither is filtered when resolved: a rating
/// against a criterion that has since been retired, or given by a user who has since been deactivated, still
/// reads back with that name — blanking either would rewrite history.
/// </para>
/// <para>
/// <see cref="PartnerId"/> is deliberately a bare id and not a named reference. Every route returning a rating
/// is already scoped to one partner, so this is the resource the caller addressed echoed back rather than a
/// reference the caller has to resolve; naming it on each row of a list the caller scoped itself would repeat,
/// once per row, an answer supplied in the request. <c>NoteResponse</c> names its owner because
/// <c>GET /api/notes</c> is flat and a page mixes owners of five kinds — a rating list cannot mix partners.
/// </para>
/// </summary>
public sealed record PartnerAssessmentRatingResponse(
    Guid Id,
    Guid PartnerId,
    CatalogueItemResponse Criterion,
    int Score,
    string? Comment,
    UserRefResponse RatedBy,
    DateTimeOffset CreatedOnUtc,
    string? CreatedBy,
    DateTimeOffset? LastModifiedOnUtc,
    string? LastModifiedBy);
