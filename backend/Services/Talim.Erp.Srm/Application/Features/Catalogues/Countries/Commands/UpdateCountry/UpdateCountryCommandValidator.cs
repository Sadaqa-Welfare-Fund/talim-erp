using FluentValidation;
using Talim.Erp.Srm.Domain.Catalogues.Countries.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Countries.Commands.UpdateCountry;

public sealed class UpdateCountryCommandValidator : AbstractValidator<UpdateCountryCommand>
{
    public UpdateCountryCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.Name).NotEmpty().MaximumLength(Country.MaxNameLength);
        RuleFor(c => c.Code).NotEmpty().Matches("^[A-Za-z]{3}$")
            .WithMessage("A country code must be exactly three letters.");
    }
}
