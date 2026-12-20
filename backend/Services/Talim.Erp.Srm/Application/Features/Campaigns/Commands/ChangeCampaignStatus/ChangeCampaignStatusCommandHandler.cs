using Ardalis.Result;
using Ardalis.SmartEnum;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Campaigns.Mappers;
using Talim.Erp.Srm.Domain.Campaigns.Enums;

namespace Talim.Erp.Srm.Application.Features.Campaigns.Commands.ChangeCampaignStatus;

/// <summary>
/// Loads the campaign, maps the target <c>CampaignStatus</c> to the matching aggregate transition, and
/// persists. The validator guarantees a known status name; the aggregate's guards enforce transition legality
/// (an illegal move throws a business-rule violation mapped to a 400 by the pipeline).
/// </summary>
public sealed class ChangeCampaignStatusCommandHandler(
    ICampaignRepository repository, ICampaignCatalogueNameResolver names, TimeProvider timeProvider)
    : IRequestHandler<ChangeCampaignStatusCommand, Result<CampaignDto>>
{
    private readonly ICampaignRepository _repository = repository;
    private readonly TimeProvider _timeProvider = timeProvider;

    public async ValueTask<Result<CampaignDto>> Handle(
        ChangeCampaignStatusCommand request, CancellationToken cancellationToken)
    {
        // With its tags: the full response this answers with names them.
        var campaign = await _repository.GetWithTagsAsync(request.Id, cancellationToken);
        if (campaign is null)
        {
            return Result<CampaignDto>.NotFound();
        }

        var target = SmartEnum<CampaignStatus>.FromName(request.Status, ignoreCase: true);

        // The domain reads no clock; each transition raises an event carrying this timestamp.
        var nowUtc = _timeProvider.GetUtcNow();

        // Route the target status to the aggregate's guarded transition. Reaching Active has three sources:
        // Restore from Archived, Reopen from Completed, Activate otherwise. Draft is not a reachable target — a
        // campaign never returns to Draft.
        if (target == CampaignStatus.Planned)
        {
            campaign.Plan(nowUtc);
        }
        else if (target == CampaignStatus.Active)
        {
            if (campaign.Status == CampaignStatus.Archived)
            {
                campaign.Restore(nowUtc);
            }
            else if (campaign.Status == CampaignStatus.Completed)
            {
                campaign.Reopen(nowUtc);
            }
            else
            {
                campaign.Activate(nowUtc);
            }
        }
        else if (target == CampaignStatus.Completed)
        {
            campaign.Complete(nowUtc);
        }
        else if (target == CampaignStatus.Archived)
        {
            campaign.Archive(nowUtc);
        }
        else
        {
            return Result<CampaignDto>.Invalid(new ValidationError
            {
                Identifier = nameof(request.Status),
                ErrorMessage = $"Cannot transition a campaign to {target.Name}.",
            });
        }

        await _repository.UpdateAsync(campaign, cancellationToken);

        var catalogueNames = await names.ResolveAsync(campaign, cancellationToken);

        return Result<CampaignDto>.Success(CampaignMappers.ToDto(campaign, catalogueNames));
    }
}
