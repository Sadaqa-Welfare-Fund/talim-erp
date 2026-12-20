using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Partners.Commands.UpdatePartner;

/// <summary>A bank account supplied when updating a partner. Deliberately this slice's own type rather than
/// one shared with create: the update is being sliced per profile section, so each slice owns its inbound
/// shape and they are expected to diverge.</summary>
public sealed record UpdatePartnerBankAccountInput(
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
/// Full-replace update of a partner's profile — what the partner is: the supplied values become the partner's
/// complete profile, and an omitted optional value clears it. Carries the target <c>Id</c>.
/// <para>
/// The assessment (risk level, recommendation summary, red flags, program-area judgements, due-diligence
/// status) is not settable here — it is what we make of the partner rather than what it is, and it travels
/// through <c>UpdatePartnerComplianceCommand</c>. Lifecycle status, approval and MoU are not settable here
/// either.
/// </para>
/// </summary>
public sealed record UpdatePartnerCommand(
    Guid Id,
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
    IReadOnlyList<UpdatePartnerBankAccountInput>? BankAccounts = null,
    IReadOnlyList<Guid>? TagIds = null)
    : IRequest<Result<PartnerDto>>, ITransactional;
