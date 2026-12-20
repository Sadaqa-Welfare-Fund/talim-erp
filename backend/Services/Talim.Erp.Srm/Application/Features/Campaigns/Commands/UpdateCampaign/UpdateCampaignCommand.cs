using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Campaigns.Commands.UpdateCampaign;

/// <summary>
/// Full-replace update of a campaign: the supplied values become the campaign's complete state, and an omitted
/// optional value clears it. Carries the target <c>Id</c>.
/// <para>
/// There is one edit surface. Status is absent by design — the lifecycle is a guarded machine that moves
/// through <c>PUT /api/campaigns/{id}/status</c>, so a status echoed back from a read and never touched cannot
/// revive a state by accident.
/// </para>
/// </summary>
public sealed record UpdateCampaignCommand(
    Guid Id,
    string Name,
    Guid? CampaignTypeId = null,
    DateTimeOffset? StartDate = null,
    DateTimeOffset? EndDate = null,
    string? Description = null,
    Guid? ManagerUserId = null,
    IReadOnlyList<Guid>? TagIds = null)
    : IRequest<Result<CampaignDto>>, ITransactional;
