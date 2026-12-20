using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Common;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Campaigns.Mappers;

namespace Talim.Erp.Srm.Application.Features.Campaigns.Commands.UpdateCampaign;

/// <summary>
/// Replaces a campaign in full. Loads it with its tag links (<c>GetWithTagsAsync</c>), verifies the referenced
/// type and tags, then applies the aggregate's focused setters. Status is
/// not touched; it moves through its own endpoint. A supplied manager id is verified through the cross-module
/// <see cref="IUserDirectory"/> seam to name an active mirrored user, before any setter runs; an omitted one
/// clears the reference and is not checked.
/// </summary>
public sealed class UpdateCampaignCommandHandler(
    ICampaignRepository repository,
    ICampaignTypeRepository campaignTypeRepository,
    IUserDirectory users,
    ICampaignCatalogueNameResolver names,
    TimeProvider timeProvider,
    IAggregateChangeProbe changes,
    ITagRepository tags)
    : IRequestHandler<UpdateCampaignCommand, Result<CampaignDto>>
{
    public async ValueTask<Result<CampaignDto>> Handle(
        UpdateCampaignCommand request, CancellationToken cancellationToken)
    {
        // GetWithTagsAsync, never GetByIdAsync: SetTags diffs against what is held, so a campaign loaded without
        // its links would re-insert every kept tag and fail rule A on a retired one it already carries.
        var campaign = await repository.GetWithTagsAsync(request.Id, cancellationToken);
        if (campaign is null)
        {
            return Result<CampaignDto>.NotFound();
        }

        if (!await campaignTypeRepository.ExistsAsync(request.CampaignTypeId!.Value, cancellationToken))
        {
            return Result<CampaignDto>.Invalid(new ValidationError
            {
                Identifier = nameof(request.CampaignTypeId),
                ErrorMessage = "The campaign type id does not exist.",
            });
        }

        // Before any setter runs: a rejected manager must leave the campaign untouched. Only a new or changed manager
        // must be active — keeping one who was deactivated or deleted since must not freeze every other edit.
        if (request.ManagerUserId is { } managerUserId
            && managerUserId != campaign.ManagerUserId
            && !await users.IsActiveUserAsync(managerUserId, cancellationToken))
        {
            return Result<CampaignDto>.Invalid(new ValidationError
            {
                Identifier = nameof(request.ManagerUserId),
                ErrorMessage = "The manager user id does not name an active user.",
            });
        }

        // Held = what the loaded campaign carries, so a retired tag it already has survives the edit.
        if (await TagAssignment.VerifyAsync(tags, request.TagIds, held: campaign.TagIds, cancellationToken) is { } tagError)
        {
            return Result<CampaignDto>.Invalid(tagError);
        }

        campaign.Rename(request.Name);
        campaign.SetType(request.CampaignTypeId!.Value);
        campaign.SetPeriod(CampaignMappers.ToPeriod(request.StartDate!.Value, request.EndDate!.Value));
        campaign.SetDescription(request.Description);
        campaign.SetManager(request.ManagerUserId, timeProvider.GetUtcNow());
        campaign.SetTags(request.TagIds);

        // After the setters, before the write is staged. RecordUpdated drops ManagerUserId from what it is
        // handed: SetManager raises its own event, so a reassignment alone must not produce a second line.
        campaign.RecordUpdated(timeProvider.GetUtcNow(), changes.ModifiedPropertyNames(campaign));

        await repository.UpdateAsync(campaign, cancellationToken);

        var catalogueNames = await names.ResolveAsync(campaign, cancellationToken);

        return Result<CampaignDto>.Success(CampaignMappers.ToDto(campaign, catalogueNames));
    }
}
