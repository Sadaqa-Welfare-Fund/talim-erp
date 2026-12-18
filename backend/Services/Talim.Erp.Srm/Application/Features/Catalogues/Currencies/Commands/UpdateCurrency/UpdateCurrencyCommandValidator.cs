using FluentValidation;
using Talim.Erp.Srm.Domain.Catalogues.Currencies.Aggregates;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Currencies.Commands.UpdateCurrency;

public sealed class UpdateCurrencyCommandValidator : AbstractValidator<UpdateCurrencyCommand>
{
    public UpdateCurrencyCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.Code)
            .NotEmpty()
            .Matches("^[A-Za-z]{3}$").WithMessage("A currency code must be exactly three letters (ISO 4217).");
        RuleFor(c => c.Name).NotEmpty().MaximumLength(Currency.MaxNameLength);
    }
}
