using FluentValidation;
using Talim.Erp.Srm.Domain.Catalogues.Cities.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Cities.Commands.CreateCities;

/// <summary>
/// The aggregate guards the same things, but it does so with GuardClauses, which throw. Validating here turns
/// a bad payload into a 400 with a field message instead of a 500. Whether the country actually exists needs
/// a query, so it is stateful and stays in the handler.
/// </summary>
public sealed class CreateCitiesCommandValidator : AbstractValidator<CreateCitiesCommand>
{
    public CreateCitiesCommandValidator()
    {
        RuleFor(c => c.CountryId).NotEmpty();

        RuleFor(c => c.Names).NotEmpty();

        RuleForEach(c => c.Names)
            .NotEmpty().WithMessage("City name is required.")
            .MaximumLength(City.MaxNameLength);
    }
}
