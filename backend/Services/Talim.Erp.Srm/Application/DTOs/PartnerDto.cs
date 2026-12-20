namespace Talim.Erp.Srm.Application.DTOs;

/// <summary>A partner's program-area judgement: the area (id + name) and the role we assign it.</summary>
public sealed record PartnerProgramAreaDto(string Id, string Name, string Role);

/// <summary>
/// The partner's primary contact, carried whole so a partner response renders without a second call — the same
/// rule every other reference on the partner follows. <c>Id</c> is the value the primary-contact endpoint
/// accepts, so it round-trips; there is no separate id field beside this object.
/// <para>
/// Deliberately not <c>ContactListItemDto</c>: that carries <c>PartnerId</c>, which here would point back at the
/// partner being read, and reusing it would tie this payload to whatever the contacts list decides to show.
/// </para>
/// </summary>
public sealed record PrimaryContactDto(
    Guid Id,
    string Name,
    string? JobTitle,
    CatalogueRefDto? City,
    CatalogueRefDto? Country,
    string Email,
    string Phone,
    CatalogueRefDto? PreferredChannel,
    CatalogueRefDto? ContactType,
    bool IsActive,
    DateTimeOffset CreatedOnUtc);

public sealed record PartnerDto(
    Guid Id,
    string Name,
    string? Website,
    string? Email,
    string? Phone,
    AddressDto? Address,
    CatalogueRefDto PartnerType,
    CatalogueRefDto Status,
    CatalogueRefDto RiskLevel,
    CatalogueRefDto DueDiligenceStatus,
    decimal? AssessmentScore,
    bool MouSigned,
    bool ApprovedForNewProjects,
    string? RecommendationSummary,
    IReadOnlyCollection<CatalogueRefDto> Countries,
    IReadOnlyCollection<CatalogueRefDto> Languages,
    IReadOnlyCollection<CatalogueRefDto> ServedProgramAreas,
    IReadOnlyCollection<PartnerProgramAreaDto> ProgramAreaJudgements,
    IReadOnlyCollection<CatalogueRefDto> RedFlags,
    IReadOnlyCollection<BankAccountDto> BankAccounts,
    PrimaryContactDto? PrimaryContact,
    DateTimeOffset CreatedOnUtc,
    UserRefDto? CreatedBy,
    DateTimeOffset? LastModifiedOnUtc,
    UserRefDto? LastModifiedBy,
    DateTimeOffset? ApprovedOnUtc,
    UserRefDto? ApprovedBy,
    string? ApprovalReason,
    DateTimeOffset? MouSignedOnUtc,
    UserRefDto? MouSignedBy,
    DateTimeOffset? DueDiligenceChangedOnUtc,
    UserRefDto? DueDiligenceChangedBy,
    IReadOnlyCollection<CatalogueRefDto> Tags);

public sealed record PartnerListItemDto(
    Guid Id,
    string Name,
    AddressDto? Address,
    CatalogueRefDto PartnerType,
    CatalogueRefDto Status,
    CatalogueRefDto RiskLevel,
    CatalogueRefDto DueDiligenceStatus,
    bool MouSigned,
    bool ApprovedForNewProjects,
    decimal? AssessmentScore,
    DateTimeOffset CreatedOnUtc);
