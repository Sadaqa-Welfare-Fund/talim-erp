using FluentValidation;

namespace Talim.Erp.Srm.Application.Features.Catalogues.Cities.Queries.ListCities;

/// <summary>The country scope is required (see the query's doc) — an empty country id is a 400 naming the
/// field, never an accidental every-country scan.</summary>
public sealed class ListCitiesQueryValidator : AbstractValidator<ListCitiesQuery>
{
    public ListCitiesQueryValidator()
    {
        RuleFor(q => q.CountryId)
            .NotEmpty()
            .WithMessage("CountryId is required to list cities.");
    }
}
