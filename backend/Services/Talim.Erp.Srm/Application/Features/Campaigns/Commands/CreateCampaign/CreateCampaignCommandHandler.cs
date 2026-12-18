using Ardalis.Result;
using Mediator;
using Talim.Erp.SharedKernel.Identity;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Campaigns.Mappers;
using CampaignAggregate = Talim.Erp.Srm.Domain.Campaigns.Aggregates.Campaign;

namespace Talim.Erp.Srm.Application.Features.Campaigns.Commands.CreateCampaign;

/// <summary>
/// Builds and persists the Campaign aggregate. Stateless input validation runs in the pipeline first; the
/// campaign type id is then verified to exist through its own repository, returning Result.Invalid when it does
/// not. A supplied manager id is verified the same way, through the cross-module <see cref="IUserDirectory"/>
/// seam — it must name a user that is mirrored locally and active. An omitted manager id is accepted unchecked:
/// the reference is optional. Named tags must exist and be active (<see cref="TagAssignment"/>) — a new campaign
/// holds none, so a retired tag is refused.
/// </summary>
public sealed class CreateCampaignCommandHandler(
    ICampaignRepository repository,
    ICampaignTypeRepository campaignTypeRepository,
    IUserDirectory users,
    TimeProvider timeProvider,
    ICampaignCatalogueNameResolver names,
    ITagRepository tags)
    : IRequestHandler<CreateCampaignCommand, Result<CampaignDto>>
{
    public async ValueTask<Result<CampaignDto>> Handle(
        CreateCampaignCommand request, CancellationToken cancellationToken)
    {
        if (!await campaignTypeRepository.ExistsAsync(request.CampaignTypeId!.Value, cancellationToken))
        {
            return Result<CampaignDto>.Invalid(new ValidationError
            {
                Identifier = nameof(request.CampaignTypeId),
                ErrorMessage = "The campaign type id does not exist.",
            });
        }

        if (request.ManagerUserId is { } managerUserId
            && !await users.IsActiveUserAsync(managerUserId, cancellationToken))
        {
            return Result<CampaignDto>.Invalid(new ValidationError
            {
                Identifier = nameof(request.ManagerUserId),
                ErrorMessage = "The manager user id does not name an active user.",
            });
        }

        if (await TagAssignment.VerifyAsync(tags, request.TagIds, held: [], cancellationToken) is { } tagError)
        {
            return Result<CampaignDto>.Invalid(tagError);
        }

        var period = CampaignMappers.ToPeriod(request.StartDate!.Value, request.EndDate!.Value);

        var campaign = CampaignAggregate.Create(
            request.Name,
            timeProvider.GetUtcNow(),
            request.CampaignTypeId!.Value,
            period,
            CampaignMappers.ToStatus(request.Status));

        campaign.SetDescription(request.Description);
        campaign.SetManager(request.ManagerUserId, timeProvider.GetUtcNow());
        campaign.SetTags(request.TagIds);

        await repository.AddAsync(campaign, cancellationToken);

        var catalogueNames = await names.ResolveAsync(campaign, cancellationToken);

        return Result<CampaignDto>.Success(CampaignMappers.ToDto(campaign, catalogueNames));
    }
}
