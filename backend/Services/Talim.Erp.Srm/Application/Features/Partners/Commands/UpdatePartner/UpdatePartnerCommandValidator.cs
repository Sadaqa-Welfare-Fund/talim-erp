using FluentValidation;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.SharedKernel.ValueObjects;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Application.Features.Partners.Commands.UpdatePartner;

/// <summary>
/// Stateless validation of an update-partner request: format and required-when-present rules, plus a required
/// <c>Id</c>. Catalogue reference existence (partner-type/country/language/program-area ids) is checked in the
/// handler. The assessment's rules (risk level, judgement roles) live with the compliance slice.
/// </summary>
public sealed class UpdatePartnerCommandValidator : AbstractValidator<UpdatePartnerCommand>
{
    public UpdatePartnerCommandValidator()
    {
        RuleFor(c => c.TagIds)
            .Must(TagAssignment.WithinCap)
            .WithMessage(TagAssignment.TooManyTagsMessage);

        RuleFor(c => c.Id)
            .NotEmpty();

        RuleFor(c => c.Name)
            .NotEmpty()
            .MaximumLength(300);

        RuleFor(c => c.Email).NotEmpty();
        // Cascade stops so an over-length address reports its length, not a format failure it does not have.
        RuleFor(c => c.Email!)
            .Cascade(CascadeMode.Stop)
            .MaximumLength(EmailAddress.MaxLength)
            .Must(email => EmailAddress.TryCreate(email, out _))
            .When(c => !string.IsNullOrWhiteSpace(c.Email))
            .WithMessage("Invalid email address format.");

        // Optional, so no NotEmpty; still checked once it holds anything. Kept identical to the create
        // validator's rule — PartnerProfileRuleConsistencyTests is what holds the two together.
        RuleFor(c => c.Phone!)
            .Cascade(CascadeMode.Stop)
            .MaximumLength(PhoneNumber.MaxLength)
            .Must(phone => PhoneNumber.TryCreate(phone, out _))
            .When(c => !string.IsNullOrWhiteSpace(c.Phone))
            .WithMessage("Invalid phone number format.");

        RuleFor(c => c.PartnerTypeId).NotEmpty().WithMessage("Partner type is required.");

        // The address is optional and partial: line 1 and the country are the anchor, the city is not, and a
        // city still requires its country. The profile write is a FULL REPLACE, so this is also the rule that
        // lets a partner created from its core alone be saved again without inventing an address for it.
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

    /// <summary>True when the request supplies any part of an address. Duplicated from the create validator
    /// deliberately, in this slice's own shape, exactly as the two commands are — the consistency test is what
    /// keeps the two from drifting apart.</summary>
    private static bool HasAnyAddressPart(UpdatePartnerCommand c) =>
        !string.IsNullOrWhiteSpace(c.AddressLine1)
        || !string.IsNullOrWhiteSpace(c.AddressLine2)
        || !string.IsNullOrWhiteSpace(c.AddressState)
        || !string.IsNullOrWhiteSpace(c.AddressPostalCode)
        || c.AddressCityId is { } city && city != Guid.Empty
        || c.AddressCountryId is { } country && country != Guid.Empty;
}
