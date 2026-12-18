namespace Talim.Erp.ApiContracts.Srm.Requests;

/// <summary>
/// Full-replace update of a partner's profile — what the partner is. Mirrors <see cref="CreatePartnerRequest"/>
/// minus the assessment; the target id comes from the route, not the body.
/// <para>
/// The assessment (risk level, recommendation summary, red flags, program-area judgements, due-diligence
/// status) is <b>not</b> settable here — it travels through <c>PUT /api/partners/{id}/compliance</c>. Lifecycle
/// status, approval and MoU are not settable here either; each has its own endpoint.
/// </para>
/// </summary>
public sealed record UpdatePartnerRequest(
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
    IReadOnlyList<Guid>? CountryIds = null,
    IReadOnlyList<Guid>? ServedProgramAreaIds = null,
    IReadOnlyList<CreatePartnerBankAccountRequest>? BankAccounts = null,
    IReadOnlyList<Guid>? TagIds = null);
