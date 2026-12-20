using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.CampaignTypes.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.CampaignTypes.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.CampaignTypes.Commands.UpdateCampaignType;

/// <summary>Full-replaces a campaign type. NotFound on unknown id; Invalid on a name or code collision with a
/// different campaign type.</summary>
public sealed class UpdateCampaignTypeCommandHandler(ICampaignTypeRepository repository)
    : IRequestHandler<UpdateCampaignTypeCommand, Result<CampaignTypeDto>>
{
    private readonly ICampaignTypeRepository _repository = repository;

    public async ValueTask<Result<CampaignTypeDto>> Handle(UpdateCampaignTypeCommand request, CancellationToken cancellationToken)
    {
        var campaignType = await _repository.GetByIdAsync(request.Id, cancellationToken);
        if (campaignType is null)
        {
            return Result<CampaignTypeDto>.NotFound();
        }

        var nameOwner = await _repository.FirstOrDefaultAsync(new CampaignTypeByNameSpecification(request.Name), cancellationToken);
        if (nameOwner is not null && nameOwner.Id != campaignType.Id)
        {
            return Invalid(nameof(request.Name), $"A campaign type named '{request.Name.Trim()}' already exists.");
        }

        var codeOwners = await _repository.ListAsync(new CampaignTypesByCodesSpecification([request.Code]), cancellationToken);
        if (codeOwners.Any(t => t.Id != campaignType.Id))
        {
            return Invalid(nameof(request.Code), $"Code '{request.Code.Trim().ToUpperInvariant()}' already belongs to another campaign type.");
        }

        campaignType.Update(request.Name, request.Code, request.IsActive);
        await _repository.UpdateAsync(campaignType, cancellationToken);

        return Result<CampaignTypeDto>.Success(CampaignTypeMappers.ToDto(campaignType));
    }

    private static Result<CampaignTypeDto> Invalid(string id, string msg) =>
        Result<CampaignTypeDto>.Invalid(new ValidationError { Identifier = id, ErrorMessage = msg });
}
