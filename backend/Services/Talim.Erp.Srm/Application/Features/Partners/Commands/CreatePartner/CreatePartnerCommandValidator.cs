using System.Linq.Expressions;
using Ardalis.SmartEnum;
using FluentValidation;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Domain.Partners.Enums;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Application.Features.Partners.Commands.CreatePartner;

/// <summary>
/// Stateless validation of a create-partner request: format, SmartEnum membership (partner type, red flags,
/// birth status), program-area role names, and required-when-present rules. Catalogue
/// reference existence (country/language/program-area ids) is stateful and is checked in the handler.
/// </summary>
public sealed class CreatePartnerCommandValidator : AbstractValidator<CreatePartnerCommand>
{
    public CreatePartnerCommandValidator()
    {
        RuleFor(c => c.TagIds)
            .Must(TagAssignment.WithinCap)
            .WithMessage(TagAssignment.TooManyTagsMessage);

        RuleFor(c => c.Name)
            .NotEmpty()
            .MaximumLength(300);

        RuleFor(c => c.RecommendationSummary)
            .MaximumLength(2000);

        RuleFor(c => c.Email).NotEmpty();
        // Cascade stops so an over-length address reports its length, not a format failure it does not have.
        RuleFor(c => c.Email!)
            .Cascade(CascadeMode.Stop)
            .MaximumLength(EmailAddress.MaxLength)
            .Must(email => EmailAddress.TryCreate(email, out _))
            .When(c => !string.IsNullOrWhiteSpace(c.Email))
            .WithMessage("Invalid email address format.");

        // Optional, so no NotEmpty; still checked once it holds anything. Cascade for the same reason the email
        // rule carries it: an over-length number should report its length, not a format failure it lacks.
        RuleFor(c => c.Phone!)
            .Cascade(CascadeMode.Stop)
            .MaximumLength(PhoneNumber.MaxLength)
            .Must(phone => PhoneNumber.TryCreate(phone, out _))
            .When(c => !string.IsNullOrWhiteSpace(c.Phone))
            .WithMessage("Invalid phone number format.");

        RuleFor(c => c.Status!)
            .Must(IsBirthStatus)
            .When(c => !string.IsNullOrWhiteSpace(c.Status))
            .WithMessage("Status at create must be 'Draft' or 'Active'.");

        // PartnerType is a catalogue reference by id; existence is checked in the handler.
        RuleFor(c => c.PartnerTypeId).NotEmpty().WithMessage("Partner type is required.");

        // Program-area references: each role name must be a valid ProgramAreaRole. Id existence is checked in the handler.
        // A judgement is ours to make; Serves is the partner's own claim and travels in ServedProgramAreaIds.
        // This rule is what produces the 400 — the aggregate's guard is only the backstop.
        RuleForEach(c => c.ProgramAreaJudgements)
            .Must(pa => SmartEnum<ProgramAreaRole>.TryFromName(pa.Role, ignoreCase: true, out var role)
                        && role != ProgramAreaRole.Serves)
            .WithMessage("'{PropertyValue}' is not a valid program-area judgement (RecommendedFor | CautionFor | AvoidFor).");

        // An empty id is not a reference. Without this the id reaches the join table's foreign key and fails at
        // insert, because the handler's existence check skips empty ids rather than rejecting them.
        RuleForEach(c => c.ProgramAreaJudgements)
            .Must(pa => pa.ProgramAreaId != Guid.Empty)
            .WithMessage("A program-area judgement requires a program-area id.");

        // The address is optional and partial: line 1 and the country are the anchor, the city is not, and a
        // city still requires its country. Supplying any one of the six means there IS an address, and an
        // address without its anchor is rejected rather than having its orphan parts dropped in silence.
        RuleFor(c => c.AddressLine1)
            .NotEmpty().WithMessage("Address line 1 is required when an address is supplied.")
            .MaximumLength(Address.MaxLineLength)
            .When(HasAnyAddressPart);

        RuleFor(c => c.AddressCountryId)
            .NotEmpty().WithMessage("Country is required when an address is supplied.")
            .When(HasAnyAddressPart);

        // Optional. Null and Guid.Empty both spelled out (NotEmpty() on Guid? compares against null) — the city
        // is a catalogue reference, so there is no length to bound, only presence.
        RuleFor(c => c.AddressCityId)
            .Must(id => id is null || id != Guid.Empty)
            .WithMessage("A city id cannot be empty.");

        RuleFor(c => c.AddressLine2).MaximumLength(Address.MaxLineLength);
        RuleFor(c => c.AddressState).MaximumLength(Address.MaxPlaceNameLength);
        RuleFor(c => c.AddressPostalCode).MaximumLength(Address.MaxPostalCodeLength);

        RuleFor(c => c.Website).MaximumLength(PartnerAggregate.MaxWebsiteLength);

        RuleForEach(c => c.BankAccounts).ChildRules(bank =>
        {
            bank.RuleFor(b => b.AccountNo).NotEmpty();
            bank.RuleFor(b => b.AccountName).NotEmpty();
            bank.RuleFor(b => b.BankName).NotEmpty();
            bank.RuleFor(b => b.Currency).NotEmpty();
        });
    }

    /// <summary>True when the request supplies any part of an address. The trigger is any of the six fields
    /// rather than line 1 alone, so a request carrying only a city or only a postal code is answered with the
    /// missing anchor instead of being quietly reduced to no address at all.</summary>
    private static bool HasAnyAddressPart(CreatePartnerCommand c) =>
        !string.IsNullOrWhiteSpace(c.AddressLine1)
        || !string.IsNullOrWhiteSpace(c.AddressLine2)
        || !string.IsNullOrWhiteSpace(c.AddressState)
        || !string.IsNullOrWhiteSpace(c.AddressPostalCode)
        || c.AddressCityId is { } city && city != Guid.Empty
        || c.AddressCountryId is { } country && country != Guid.Empty;

    private void CatalogueListRule<TEnum>(
        Expression<Func<CreatePartnerCommand, IEnumerable<string>?>> selector, string catalogue)
        where TEnum : SmartEnum<TEnum> =>
        RuleForEach(selector)
            .Must(value => IsInCatalogue<TEnum>(value))
            .WithMessage($"'{{PropertyValue}}' is not a valid {catalogue}.");

    private static bool IsInCatalogue<TEnum>(string? name) where TEnum : SmartEnum<TEnum> =>
        !string.IsNullOrWhiteSpace(name) && SmartEnum<TEnum>.TryFromName(name, ignoreCase: true, out _);

    private static bool IsBirthStatus(string? name) =>
        !string.IsNullOrWhiteSpace(name)
        && SmartEnum<PartnerStatus>.TryFromName(name, ignoreCase: true, out var status)
        && (status == PartnerStatus.Draft || status == PartnerStatus.Active);
}
