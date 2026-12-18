using Ardalis.SmartEnum;
using FluentValidation;
using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Application.Common.Tags;
using Talim.Erp.Srm.Domain.Contacts.Enums;

namespace Talim.Erp.Srm.Application.Features.Contacts.Commands.CreateContact;

/// <summary>
/// Stateless validation of one contact within a submission. Every rule here is the rule that governed a single
/// create before the batch shape existed — moved wholesale, not rewritten. Applied through
/// <c>RuleForEach</c>, so each message is addressed to its entry: <c>Contacts[2].Email</c> rather than
/// <c>Email</c>. Catalogue reference existence (country, language and partner ids) is stateful and is checked
/// in the handler. Activeness is not a create input — a contact is born active.
/// </summary>
public sealed class CreateContactItemValidator : AbstractValidator<CreateContactItem>
{
    public CreateContactItemValidator()
    {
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

        // The preferred channel at create is restricted to the two channels every contact carries. WhatsApp
        // becomes selectable once a number exists, which is an update. This is now the only enforcement of the
        // create-time channel restriction. The aggregate's guard was the backstop for a caller bypassing the
        // pipeline, and it went when the channel left the factory signature.
        RuleFor(c => c.PreferredChannel!)
            .Must(IsBirthChannel)
            .When(c => !string.IsNullOrWhiteSpace(c.PreferredChannel))
            .WithMessage("Preferred channel at create must be 'Email' or 'Phone'; "
                         + "WhatsApp requires a number, which arrives through an update.");

        // An empty id is not a reference. Without this the id reaches the join table's foreign key and fails
        // at insert, because the handler's existence check skips empty ids rather than rejecting them.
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

    private static bool IsBirthChannel(string channel) =>
        SmartEnum<ContactChannel>.TryFromName(channel, ignoreCase: true, out var resolved)
        && (resolved == ContactChannel.Email || resolved == ContactChannel.Phone);
}

public sealed class CreateContactCommandValidator : AbstractValidator<CreateContactCommand>
{
    /// <summary>The ceiling on one submission. See the rule that uses it for why contacts need one where
    /// ratings do not.</summary>
    public const int MaxContactsPerRequest = 50;

    public CreateContactCommandValidator()
    {
        // NotNull is separate from NotEmpty so a missing `contacts` property fails here rather than throwing
        // inside the rules below, and Cascade.Stop keeps a null answering once. Without it a null fails both
        // rules: WithMessage binds only to the rule before it, so the response carried this message alongside
        // FluentValidation's default -- and giving both rules the same message only turns that into the same
        // sentence twice.
        RuleFor(c => c.Contacts)
            .Cascade(CascadeMode.Stop)
            .NotNull()
            .WithMessage("A submission must carry at least one contact.")
            .NotEmpty()
            .WithMessage("A submission must carry at least one contact.");

        // Nothing bounds a contact batch structurally — unlike the ratings batch, where a partner type has a
        // finite criteria set and each may appear once. An uncapped list on an authenticated but unprivileged
        // route is a denial-of-service shape, so the ceiling is explicit.
        RuleFor(c => c.Contacts)
            .Must(contacts => contacts.Count <= MaxContactsPerRequest)
            .When(c => c.Contacts is { Count: > 0 })
            .WithMessage($"A submission may carry at most {MaxContactsPerRequest} contacts.");

        // One person, once, per submission. This constrains the PAYLOAD, not the stored data: contact emails
        // are not unique and this does not make them so. The same address twice in one submission is a typing
        // error, and honouring it would silently create two records the user believes are one. The message
        // names the offending addresses for the same reason the per-entry rules are indexed.
        RuleFor(c => c.Contacts)
            .Must(contacts => RepeatedEmails(contacts).Count == 0)
            .When(c => c.Contacts is { Count: > 0 })
            .WithMessage(c => DuplicateEmailMessage(RepeatedEmails(c.Contacts)));

        RuleForEach(c => c.Contacts).SetValidator(new CreateContactItemValidator());
    }

    private static IReadOnlyList<string> RepeatedEmails(IReadOnlyList<CreateContactItem> contacts) =>
        [.. contacts
            .Where(c => !string.IsNullOrWhiteSpace(c.Email))
            .GroupBy(c => c.Email!.Trim(), StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)];

    /// <summary>Singular for one repeated address, plural for several — "Email address X appears" reads wrong
    /// once a second offending address joins the list.</summary>
    private static string DuplicateEmailMessage(IReadOnlyList<string> repeated)
    {
        var noun = repeated.Count == 1 ? "Email address" : "Email addresses";
        var verb = repeated.Count == 1 ? "appears" : "appear";
        return $"{noun} {string.Join(", ", repeated)} {verb} more than once in this submission. Each contact "
               + "must have its own address.";
    }
}
