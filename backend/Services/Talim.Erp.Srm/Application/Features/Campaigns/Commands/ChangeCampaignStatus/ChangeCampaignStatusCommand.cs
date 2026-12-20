using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Campaigns.Commands.ChangeCampaignStatus;

/// <summary>
/// Changes a campaign's status via a guarded lifecycle transition. The target is a <c>CampaignStatus</c> name;
/// the aggregate's transition methods enforce which current → target moves are legal. Status is never set on
/// create-time editing or update — this is the only mutator of it.
/// </summary>
public sealed record ChangeCampaignStatusCommand(Guid Id, string Status)
    : IRequest<Result<CampaignDto>>, ITransactional;
