using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Partners.Commands.CreatePartner;

/// <summary>A bank account supplied when creating a partner.</summary>
public sealed record CreatePartnerBankAccountInput(
    string AccountNo,
    string AccountName,
    string BankName,
    string? Branch,
    string? Address,
    string? SwiftCode,
    string? Iban,
    string Currency,
    bool IsOfficial);

/// <summary>A program-area judgement supplied when creating a partner: the area id plus the role name
/// (RecommendedFor | CautionFor | AvoidFor). <c>Serves</c> is rejected — it is the partner's claim, not our
/// judgement, and travels in <c>ServedProgramAreaIds</c>.</summary>
public sealed record CreatePartnerProgramAreaInput(Guid ProgramAreaId, string Role);

public sealed record CreatePartnerCommand(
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
    IReadOnlyList<CreatePartnerProgramAreaInput>? ProgramAreaJudgements = null,
    IReadOnlyList<Guid>? RedFlagIds = null,
    IReadOnlyList<CreatePartnerBankAccountInput>? BankAccounts = null,
    string? Status = null,
    IReadOnlyList<Guid>? TagIds = null)
    : IRequest<Result<PartnerDto>>, ITransactional;
