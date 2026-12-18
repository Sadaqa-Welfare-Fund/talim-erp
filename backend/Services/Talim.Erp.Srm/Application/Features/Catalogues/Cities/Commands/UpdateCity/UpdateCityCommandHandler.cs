using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.Cities.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Cities.Commands.UpdateCity;

/// <summary>Loads the city, full-replaces its editable fields and persists. NotFound on unknown id, Invalid
/// on a name collision with a different city <em>of the same country</em>.</summary>
public sealed class UpdateCityCommandHandler(ICityRepository repository)
    : IRequestHandler<UpdateCityCommand, Result<CityDto>>
{
    private readonly ICityRepository _repository = repository;

    public async ValueTask<Result<CityDto>> Handle(
        UpdateCityCommand request, CancellationToken cancellationToken)
    {
        var city = await _repository.GetByIdAsync(request.Id, cancellationToken);
        if (city is null)
        {
            return Result<CityDto>.NotFound();
        }

        // Scoped to the city's own country — which is read off the loaded row rather than taken from the
        // request, because the parent link is immutable and the caller never supplies it.
        var existing = await _repository.FirstOrDefaultAsync(
            new CityByNameSpecification(city.CountryId, request.Name), cancellationToken);
        if (existing is not null && existing.Id != city.Id)
        {
            return Result<CityDto>.Invalid(new ValidationError
            {
                Identifier = nameof(request.Name),
                ErrorMessage = $"A city named '{request.Name.Trim()}' already exists for this country.",
            });
        }

        city.Update(request.Name, request.IsActive);
        await _repository.UpdateAsync(city, cancellationToken);

        return Result<CityDto>.Success(CityMappers.ToDto(city));
    }
}
