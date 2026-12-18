namespace Talim.Erp.ApiContracts.Srm.Responses;

/// <summary>
/// A partner's postal address. Line 1 and the country are its anchor; <c>City</c> is optional, so a partner
/// whose city nobody recorded reads back with a country and no city rather than with no address at all.
/// </summary>
public sealed record AddressResponse(
    string Line1,
    string? Line2,
    CatalogueItemResponse? City,
    string? State,
    string? PostalCode,
    CatalogueItemResponse Country);

/// <summary>Our judgement of a partner for a program area: the area (id + name) and the role we assign it
/// (RecommendedFor | CautionFor | AvoidFor). Never `Serves` — that is the partner's own claim, carried by
/// <c>ServedProgramAreas</c>.
/// <para>
/// <c>Id</c> is the program area's, and it is the value a write sends back in
/// <c>programAreaJudgements[].programAreaId</c>. The role stays a bare code rather than a nested
/// <c>{ id, name }</c>: it is a discriminator a client branches on, not a label it renders.
/// </para></summary>
public sealed record PartnerProgramAreaResponse(string Id, string Name, string Role);

/// <summary>
/// The partner's primary contact, whole rather than by id: a client renders it from the partner response alone,
/// with no second call. <c>Id</c> is what <c>PUT /api/partners/{id}/primary-contact</c> accepts, so the value
/// read is the value written — which is why no separate <c>primaryContactId</c> travels beside it.
/// <para>
/// The partner link the contact carries elsewhere is omitted here: it would point back at the partner being read.
/// </para>
/// </summary>
public sealed record PrimaryContactResponse(
    Guid Id,
    string Name,
    string? JobTitle,
    CatalogueItemResponse? City,
    CatalogueItemResponse? Country,
    string Email,
    string Phone,
    CatalogueItemResponse? PreferredChannel,
    CatalogueItemResponse? ContactType,
    bool IsActive,
    DateTimeOffset CreatedOnUtc);

public sealed record BankAccountResponse(
    string AccountNo,
    string AccountName,
    string BankName,
    string? Branch,
    string? Address,
    string? SwiftCode,
    string? Iban,
    string Currency,
    bool IsOfficial);

public sealed record PartnerResponse(
    Guid Id,
    string Name,
    string? Website,
    string? Email,
    string? Phone,
    AddressResponse? Address,
    CatalogueItemResponse PartnerType,
    CatalogueItemResponse Status,
    CatalogueItemResponse RiskLevel,
    CatalogueItemResponse DueDiligenceStatus,
    /// <summary>The overall assessment score, or null when the partner has no ratings — never zero. Derived
    /// from the ratings, not entered. The same figure `GET /api/partners/{id}/assessment-score` returns as
    /// `overallScore`, which additionally carries the per-criterion breakdown behind it.</summary>
    decimal? AssessmentScore,
    bool MouSigned,
    bool ApprovedForNewProjects,
    string? RecommendationSummary,
    IReadOnlyCollection<CatalogueItemResponse> Countries,
    IReadOnlyCollection<CatalogueItemResponse> Languages,
    IReadOnlyCollection<CatalogueItemResponse> ServedProgramAreas,
    IReadOnlyCollection<PartnerProgramAreaResponse> ProgramAreaJudgements,
    IReadOnlyCollection<CatalogueItemResponse> RedFlags,
    IReadOnlyCollection<BankAccountResponse> BankAccounts,
    PrimaryContactResponse? PrimaryContact,
    DateTimeOffset CreatedOnUtc,
    UserRefResponse? CreatedBy,
    /// <summary>When and by whom the partner row was last written; null until its first edit.</summary>
    DateTimeOffset? LastModifiedOnUtc,
    UserRefResponse? LastModifiedBy,
    DateTimeOffset? ApprovedOnUtc,
    UserRefResponse? ApprovedBy,
    string? ApprovalReason,
    DateTimeOffset? MouSignedOnUtc,
    UserRefResponse? MouSignedBy,
    /// <summary>When and by whom the due-diligence status last moved; null when it never has (or moved before
    /// this was recorded).</summary>
    DateTimeOffset? DueDiligenceChangedOnUtc,
    UserRefResponse? DueDiligenceChangedBy,
    IReadOnlyCollection<CatalogueItemResponse> Tags);

/// <summary>The partner list item. Carries <c>PartnerType</c> — the one catalogue it references — and no
/// others: the list joins no catalogue link table, so countries/languages/program areas/red flags are the
/// detail read's business, not this one's.</summary>
public sealed record PartnerListItemResponse(
    Guid Id,
    string Name,
    AddressResponse? Address,
    CatalogueItemResponse PartnerType,
    CatalogueItemResponse Status,
    CatalogueItemResponse RiskLevel,
    /// <summary>With <c>MouSigned</c>, <c>ApprovedForNewProjects</c> and <c>Status</c>, the steps the list row's
    /// onboarding timeline draws.</summary>
    CatalogueItemResponse DueDiligenceStatus,
    bool MouSigned,
    bool ApprovedForNewProjects,
    /// <summary>The partner's overall assessment score, or null when it has no ratings — never zero. The
    /// sort this list offers orders by it, and a list ordered by an invisible value is confusing.</summary>
    decimal? AssessmentScore,
    DateTimeOffset CreatedOnUtc);
