using FluentValidation;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Countries.Commands.CreateCountries;

public sealed class CreateCountriesCommandValidator : AbstractValidator<CreateCountriesCommand>
{
    public CreateCountriesCommandValidator()
    {
        RuleFor(c => c.Countries).NotEmpty();

        RuleForEach(c => c.Countries).ChildRules(t =>
        {
            t.RuleFor(x => x.Name).NotEmpty().WithMessage("Country name is required.").MaximumLength(Country.MaxNameLength);
            t.RuleFor(x => x.Code)
                .NotEmpty().WithMessage("Country code is required.")
                .Matches("^[A-Za-z]{3}$").WithMessage("A country code must be exactly three letters.");
        });
    }
}
