using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Partners.Commands.ChangePartnerStatus;

/// <summary>
/// Changes a partner's status via a guarded lifecycle transition. The target is a
/// <c>PartnerStatus</c> name; the aggregate's transition methods enforce which
/// current -> target moves are legal. Status is never set on create or update —
/// this is the only mutator of it.
/// </summary>
public sealed record ChangePartnerStatusCommand(Guid Id, string Status)
    : IRequest<Result<PartnerDto>>, ITransactional;
