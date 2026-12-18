namespace Talim.Erp.ApiContracts.Srm.Requests;

public sealed record CreatePartnerBankAccountRequest(
    string AccountNo,
    string AccountName,
    string BankName,
    string? Branch,
    string? Address,
    string? SwiftCode,
    string? Iban,
    string Currency,
    bool IsOfficial);

/// <summary>
/// Creates a partner. Only the core is required; the assessment fields are optional and take their defaults
/// when omitted — the summary, red flags and judgements stay empty. Due diligence starts <c>NotStarted</c>,
/// the MoU unsigned and the partner unapproved; those are not settable here.
/// The risk level is not settable at all: it is derived from the partner's assessment score, and a partner
/// nobody has rated is <c>Unassessed</c> rather than <c>Low</c>.
/// <para>
/// A client still sending <c>riskLevel</c> is not rejected: the gateway leaves
/// <c>UnmappedMemberHandling</c> at System.Text.Json's default of ignoring unknown members. Tightening that —
/// here with an attribute, or globally in <c>GatewayServiceCollectionExtensions</c> — would start returning 400
/// to every client written against the previous contract, across the whole API rather than this endpoint.
/// Nothing pins this; there is no HTTP test level in this repository.
/// </para>
/// </summary>
public sealed record CreatePartnerRequest(
    string Name,
    Guid? PartnerTypeId = null,
    string? Email = null,
    string? Phone = null,
    string? Website = null,
    string? AddressLine1 = null,
    string? AddressLine2 = null,
    Guid? AddressCityId = null,
    string? AddressState = null,
    string? AddressPostalCode = null,
    Guid? AddressCountryId = null,
    string? RecommendationSummary = null,
    IReadOnlyList<Guid>? CountryIds = null,
    IReadOnlyList<Guid>? ServedProgramAreaIds = null,
    IReadOnlyList<PartnerProgramAreaRequest>? ProgramAreaJudgements = null,
    IReadOnlyList<Guid>? RedFlagIds = null,
    IReadOnlyList<CreatePartnerBankAccountRequest>? BankAccounts = null,
    string? Status = null,
    IReadOnlyList<Guid>? TagIds = null);
