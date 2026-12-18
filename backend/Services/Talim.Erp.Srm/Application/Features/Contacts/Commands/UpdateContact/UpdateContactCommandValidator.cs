using Ardalis.SmartEnum;
using FluentValidation;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Domain.Contacts.Enums;

namespace Talim.Erp.Srm.Application.Features.Contacts.Commands.UpdateContact;

/// <summary>
/// Stateless validation of an update-contact request. Mirrors the create's format and membership rules, and
/// diverges on one: the preferred channel accepts all three channels here (WhatsApp becomes selectable once a
/// number exists), where create is restricted to Email or Phone.
/// <para>
/// Whether the named channel is actually populated is an invariant across several fields at once, so it is the
/// aggregate's <c>SetChannels</c> that decides it — this validator only rejects a value that names no channel.
/// Catalogue reference existence is stateful and is checked in the handler.
/// </para>
/// </summary>
public sealed class UpdateContactCommandValidator : AbstractValidator<UpdateContactCommand>
{
    public UpdateContactCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.TagIds).Must(TagAssignment.WithinCap).WithMessage(TagAssignment.TooManyTagsMessage);

        RuleFor(c => c.Name)
            .NotEmpty()
            .MaximumLength(300);

        RuleFor(c => c.JobTitle).MaximumLength(200);

        // Both optional, but a supplied id must be a real reference, not Guid.Empty. Absent stays legal;
        // broken is a named 400 here rather than the domain exception the aggregate's guard would raise.
        RuleFor(c => c.CountryId)
            .Must(id => id != Guid.Empty)
            .When(c => c.CountryId is not null)
            .WithMessage("A country reference requires a country id.");

        RuleFor(c => c.CityId)
            .Must(id => id != Guid.Empty)
            .When(c => c.CityId is not null)
            .WithMessage("A city reference requires a city id.");

        RuleFor(c => c.PartnerId)
            .Must(id => id != Guid.Empty)
            .When(c => c.PartnerId is not null)
            .WithMessage("A partner reference requires a partner id.");

        // A presence relationship between two fields of one request: no query, so it is the validator's, not
        // the handler's. The aggregate guards it again for a caller outside the pipeline.
        RuleFor(c => c.CityId)
            .Must((command, _) => command.CountryId is not null)
            .When(c => c.CityId is not null)
            .WithMessage("A city cannot be recorded without its country.");

        RuleFor(c => c.ContactType!)
            .Must(t => SmartEnum<ContactType>.TryFromName(t, ignoreCase: true, out _))
            .When(c => !string.IsNullOrWhiteSpace(c.ContactType))
            .WithMessage("'{PropertyValue}' is not a valid contact type.");

        RuleFor(c => c.Email).NotEmpty();
        // Cascade stops so an over-length address reports its length, not a format failure it does not have.
        RuleFor(c => c.Email!)
            .Cascade(CascadeMode.Stop)
            .MaximumLength(EmailAddress.MaxLength)
            .Must(email => EmailAddress.TryCreate(email, out _))
            .When(c => !string.IsNullOrWhiteSpace(c.Email))
            .WithMessage("Invalid email address format.");

        RuleFor(c => c.Phone).NotEmpty();
        RuleFor(c => c.Phone!)
            .Cascade(CascadeMode.Stop)
            .MaximumLength(PhoneNumber.MaxLength)
            .Must(phone => PhoneNumber.TryCreate(phone, out _))
            .When(c => !string.IsNullOrWhiteSpace(c.Phone))
            .WithMessage("Invalid phone number format.");

        RuleFor(c => c.Whatsapp!)
            .Cascade(CascadeMode.Stop)
            .MaximumLength(PhoneNumber.MaxLength)
            .Must(phone => PhoneNumber.TryCreate(phone, out _))
            .When(c => !string.IsNullOrWhiteSpace(c.Whatsapp))
            .WithMessage("Invalid WhatsApp number format.");

        RuleFor(c => c.EmergencyContact!)
            .Cascade(CascadeMode.Stop)
            .MaximumLength(PhoneNumber.MaxLength)
            .Must(phone => PhoneNumber.TryCreate(phone, out _))
            .When(c => !string.IsNullOrWhiteSpace(c.EmergencyContact))
            .WithMessage("Invalid emergency contact number format.");

        // Optional, and all three are selectable — the second is the opposite of create, which is restricted
        // to Email or Phone. An absent value clears the preference rather than defaulting.
        RuleFor(c => c.PreferredChannel!)
            .Must(ch => SmartEnum<ContactChannel>.TryFromName(ch, ignoreCase: true, out _))
            .When(c => !string.IsNullOrWhiteSpace(c.PreferredChannel))
            .WithMessage("'{PropertyValue}' is not a valid contact channel.");

        RuleForEach(c => c.LanguageIds)
            .Must(id => id != Guid.Empty)
            .WithMessage("A language reference requires a language id.");

        RuleForEach(c => c.AdditionalEmails)
            .Must(email => EmailAddress.TryCreate(email, out _))
            .WithMessage("'{PropertyValue}' is not a valid email address.");

        RuleForEach(c => c.AdditionalPhones)
            .Must(phone => PhoneNumber.TryCreate(phone, out _))
            .WithMessage("'{PropertyValue}' is not a valid phone number.");
    }
}
