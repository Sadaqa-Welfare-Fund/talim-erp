using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Partners.Commands.SetPartnerApproval;

/// <summary>
/// Sets a partner's approval-for-new-projects gate (target-state: <c>Approved</c> routes to approve,
/// otherwise revoke), recording the current user, timestamp and optional reason.
/// </summary>
public sealed record SetPartnerApprovalCommand(Guid Id, bool Approved, string? Reason = null)
    : IRequest<Result<PartnerDto>>, ITransactional;
