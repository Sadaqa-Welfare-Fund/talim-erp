using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.RedFlags.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.RedFlags.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.RedFlags.Commands.UpdateRedFlag;

/// <summary>Loads the red flag, full-replaces its editable fields and persists. NotFound on unknown id,
/// Invalid on a name collision with a different red flag.</summary>
public sealed class UpdateRedFlagCommandHandler(IRedFlagRepository repository)
    : IRequestHandler<UpdateRedFlagCommand, Result<RedFlagDto>>
{
    private readonly IRedFlagRepository _repository = repository;

    public async ValueTask<Result<RedFlagDto>> Handle(UpdateRedFlagCommand request, CancellationToken cancellationToken)
    {
        var redFlag = await _repository.GetByIdAsync(request.Id, cancellationToken);
        if (redFlag is null)
        {
            return Result<RedFlagDto>.NotFound();
        }

        var existing = await _repository.FirstOrDefaultAsync(
            new RedFlagByNameSpecification(request.Name), cancellationToken);
        if (existing is not null && existing.Id != redFlag.Id)
        {
            return Result<RedFlagDto>.Invalid(new ValidationError
            {
                Identifier = nameof(request.Name),
                ErrorMessage = $"A red flag named '{request.Name.Trim()}' already exists.",
            });
        }

        redFlag.Update(request.Name, request.IsActive);
        await _repository.UpdateAsync(redFlag, cancellationToken);

        return Result<RedFlagDto>.Success(RedFlagMappers.ToDto(redFlag));
    }
}
