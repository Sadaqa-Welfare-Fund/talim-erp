using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.PartnerTypes.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.PartnerTypes.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.PartnerTypes.Commands.UpdatePartnerType;

/// <summary>Loads the partner type, full-replaces its editable fields and persists. NotFound on unknown id,
/// Invalid on a name collision with a different partner type.</summary>
public sealed class UpdatePartnerTypeCommandHandler(IPartnerTypeRepository repository)
    : IRequestHandler<UpdatePartnerTypeCommand, Result<PartnerTypeDto>>
{
    private readonly IPartnerTypeRepository _repository = repository;

    public async ValueTask<Result<PartnerTypeDto>> Handle(UpdatePartnerTypeCommand request, CancellationToken cancellationToken)
    {
        var partnerType = await _repository.GetByIdAsync(request.Id, cancellationToken);
        if (partnerType is null)
        {
            return Result<PartnerTypeDto>.NotFound();
        }

        var existing = await _repository.FirstOrDefaultAsync(
            new PartnerTypeByNameSpecification(request.Name), cancellationToken);
        if (existing is not null && existing.Id != partnerType.Id)
        {
            return Result<PartnerTypeDto>.Invalid(new ValidationError
            {
                Identifier = nameof(request.Name),
                ErrorMessage = $"A partner type named '{request.Name.Trim()}' already exists.",
            });
        }

        partnerType.Update(request.Name, request.IsActive);
        await _repository.UpdateAsync(partnerType, cancellationToken);

        return Result<PartnerTypeDto>.Success(PartnerTypeMappers.ToDto(partnerType));
    }
}
