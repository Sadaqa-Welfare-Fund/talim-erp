using FluentValidation;
using Talim.Erp.Srm.Domain.Catalogues.Currencies.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Currencies.Commands.CreateCurrencies;

public sealed class CreateCurrenciesCommandValidator : AbstractValidator<CreateCurrenciesCommand>
{
    public CreateCurrenciesCommandValidator()
    {
        RuleFor(c => c.Currencies).NotEmpty();

        RuleForEach(c => c.Currencies).ChildRules(currency =>
        {
            currency.RuleFor(x => x.Code)
                .NotEmpty().WithMessage("Currency code is required.")
                .Matches("^[A-Za-z]{3}$").WithMessage("A currency code must be exactly three letters (ISO 4217).");
            currency.RuleFor(x => x.Name)
                .NotEmpty().WithMessage("Currency name is required.")
                .MaximumLength(Currency.MaxNameLength);
        });
    }
}
