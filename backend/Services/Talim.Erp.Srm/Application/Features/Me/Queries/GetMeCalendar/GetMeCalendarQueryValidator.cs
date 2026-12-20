using FluentValidation;

namespace Talim.Erp.Srm.Application.Features.Me.Queries.GetMeCalendar;

/// <summary>Both bounds required, a non-empty window (<c>from &lt; to</c>, compared as instants), and no wider
/// than <see cref="GetMeCalendarQuery.MaxSpanDays"/> days.</summary>
public sealed class GetMeCalendarQueryValidator : AbstractValidator<GetMeCalendarQuery>
{
    public GetMeCalendarQueryValidator()
    {
        RuleFor(q => q.From).NotNull();
        RuleFor(q => q.To).NotNull();

        When(q => q.From is not null && q.To is not null, () =>
        {
            RuleFor(q => q.To)
                .Must((q, to) => q.From!.Value < to!.Value)
                .WithMessage("'to' must be after 'from'.");

            RuleFor(q => q.To)
                .Must((q, to) => to!.Value - q.From!.Value <= TimeSpan.FromDays(GetMeCalendarQuery.MaxSpanDays))
                .WithMessage($"The window may span at most {GetMeCalendarQuery.MaxSpanDays} days.");
        });
    }
}
