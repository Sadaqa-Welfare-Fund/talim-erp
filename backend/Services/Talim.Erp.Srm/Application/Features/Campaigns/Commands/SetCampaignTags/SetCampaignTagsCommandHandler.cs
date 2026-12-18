using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Campaigns.Mappers;

namespace Talim.Erp.Srm.Application.Features.Campaigns.Commands.SetCampaignTags;

/// <summary>
/// Loads the campaign, verifies the new tag set under rule A (held = the tags it carries, so a retired tag it already
/// has survives), replaces the set and records the change. The response carries the whole campaign with its
/// references — the SRM write convention.
/// </summary>
public sealed class SetCampaignTagsCommandHandler(
    ICampaignRepository repository,
    ICampaignCatalogueNameResolver names,
    ITagRepository tags,
    TimeProvider timeProvider,
    IAggregateChangeProbe changes)
    : IRequestHandler<SetCampaignTagsCommand, Result<CampaignDto>>
{
    public async ValueTask<Result<CampaignDto>> Handle(
        SetCampaignTagsCommand request, CancellationToken cancellationToken)
    {
        // GetWithTagsAsync: SetTags diffs against the loaded links, so a campaign loaded without them would re-insert every
        // held tag and fail rule A on a retired one it already carries.
        var campaign = await repository.GetWithTagsAsync(request.Id, cancellationToken);
        if (campaign is null)
        {
            return Result<CampaignDto>.NotFound();
        }

        if (await TagAssignment.VerifyAsync(tags, request.TagIds, held: campaign.TagIds, cancellationToken) is { } tagError)
        {
            return Result<CampaignDto>.Invalid(tagError);
        }

        campaign.SetTags(request.TagIds);
        campaign.RecordUpdated(timeProvider.GetUtcNow(), changes.ModifiedPropertyNames(campaign));

        await repository.UpdateAsync(campaign, cancellationToken);

        var catalogueNames = await names.ResolveAsync(campaign, cancellationToken);

        return Result<CampaignDto>.Success(CampaignMappers.ToDto(campaign, catalogueNames));
    }
}
