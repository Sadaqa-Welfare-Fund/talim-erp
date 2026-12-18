using Ardalis.Result;
using Mediator;
using Talim.Erp.Srm.Application.Contracts.Persistence;
using Talim.Erp.Srm.Application.DTOs;
using Talim.Erp.Srm.Application.Features.Catalogues.Countries.Mappers;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Specifications;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Countries.Commands.UpdateCountry;

/// <summary>Full-replaces a country. NotFound on unknown id; Invalid on a name or code collision with a
/// different country.</summary>
public sealed class UpdateCountryCommandHandler(ICountryRepository repository)
    : IRequestHandler<UpdateCountryCommand, Result<CountryDto>>
{
    private readonly ICountryRepository _repository = repository;

    public async ValueTask<Result<CountryDto>> Handle(UpdateCountryCommand request, CancellationToken cancellationToken)
    {
        var country = await _repository.GetByIdAsync(request.Id, cancellationToken);
        if (country is null)
        {
            return Result<CountryDto>.NotFound();
        }

        var nameOwner = await _repository.FirstOrDefaultAsync(new CountryByNameSpecification(request.Name), cancellationToken);
        if (nameOwner is not null && nameOwner.Id != country.Id)
        {
            return Invalid(nameof(request.Name), $"A country named '{request.Name.Trim()}' already exists.");
        }

        var codeOwners = await _repository.ListAsync(new CountriesByCodesSpecification([request.Code]), cancellationToken);
        if (codeOwners.Any(t => t.Id != country.Id))
        {
            return Invalid(nameof(request.Code), $"Code '{request.Code.Trim().ToUpperInvariant()}' already belongs to another country.");
        }

        country.Update(request.Name, request.Code, request.IsActive);
        await _repository.UpdateAsync(country, cancellationToken);

        return Result<CountryDto>.Success(CountryMappers.ToDto(country));
    }

    private static Result<CountryDto> Invalid(string id, string msg) =>
        Result<CountryDto>.Invalid(new ValidationError { Identifier = id, ErrorMessage = msg });
}
