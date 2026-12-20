using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Behaviors;
using Talim.Erp.Srm.Application.DTOs;

namespace Talim.Erp.Srm.Application.Features.Campaigns.Commands.CreateCampaign;

/// <summary>
/// Creates a campaign from its required core (name, type, start, end) plus the optional description, manager and
/// an initial status.
/// <para>
/// This slice owns its own inbound shape rather than sharing one with the update: <c>Status</c> is settable at
/// birth and never afterwards (the update has no status field), so the two are on divergent paths.
/// </para>
/// </summary>
public sealed record CreateCampaignCommand(
    string Name,
    Guid? CampaignTypeId = null,
    DateTimeOffset? StartDate = null,
    DateTimeOffset? EndDate = null,
    string? Description = null,
    Guid? ManagerUserId = null,
    string? Status = null,
    IReadOnlyList<Guid>? TagIds = null)
    : IRequest<Result<CampaignDto>>, ITransactional;
