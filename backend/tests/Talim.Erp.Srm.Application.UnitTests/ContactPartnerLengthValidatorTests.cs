using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Application.Features.Contacts.Commands.CreateContact;
using Talim.Erp.Srm.Application.Features.Contacts.Commands.UpdateContact;
using Talim.Erp.Srm.Application.Features.Partners.Commands.CreatePartner;
using Talim.Erp.Srm.Application.Features.Partners.Commands.UpdatePartner;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Application.UnitTests;

// Twelve capped columns across Contact and Partner had no length rule on either write surface: a well-formed
// but over-length value passed validation and died at INSERT as an unhandled 500. Each case here asserts both
// sides of the boundary against the constant that declares it, so raising a column later moves the test with
// it rather than leaving it pinned to a stale number.
public class ContactPartnerLengthValidatorTests
{
    private readonly CreateContactCommandValidator _createContact = new();
    private readonly UpdateContactCommandValidator _updateContact = new();
    private readonly CreatePartnerCommandValidator _createPartner = new();
    private readonly UpdatePartnerCommandValidator _updatePartner = new();

    private static string Email(int length) => new string('a', length - "@example.com".Length) + "@example.com";

    private static string Phone(int length) => "+" + new string('0', length - 1);

    private static string Text(int length) => new string('a', length);

    private static bool HasErrorFor(FluentValidation.Results.ValidationResult result, string property) =>
        result.Errors.Any(e => e.PropertyName == property);

    // ── Contact ──────────────────────────────────────────────────────────────

    // Wrapped in the single-entry envelope the batch shape now requires; the item validator runs through
    // RuleForEach, so its errors carry the "Contacts[0]." prefix asserted below.
    private CreateContactCommand ContactCreate(
        string? email = null, string? phone = null, string? whatsapp = null, string? emergency = null) =>
        new([new CreateContactItem(
            Name: "Amina",
            ContactType: "Primary",
            Email: email ?? "amina@acme.org",
            Phone: phone ?? "+254700000000",
            CountryId: Guid.NewGuid(),
            CityId: Guid.NewGuid(),
            Whatsapp: whatsapp,
            EmergencyContact: emergency)]);

    private UpdateContactCommand ContactUpdate(
        string? email = null, string? phone = null, string? whatsapp = null, string? emergency = null) =>
        new(
            Id: Guid.NewGuid(),
            Name: "Amina",
            PreferredChannel: "Email",
            ContactType: "Primary",
            Email: email ?? "amina@acme.org",
            Phone: phone ?? "+254700000000",
            CountryId: Guid.NewGuid(),
            CityId: Guid.NewGuid(),
            Whatsapp: whatsapp,
            EmergencyContact: emergency);

    [Fact]
    public void Contact_EmailAtMax_Passes_AndOverMax_Fails()
    {
        Assert.True(_createContact.Validate(ContactCreate(email: Email(EmailAddress.MaxLength))).IsValid);
        Assert.True(_updateContact.Validate(ContactUpdate(email: Email(EmailAddress.MaxLength))).IsValid);

        Assert.False(_createContact.Validate(ContactCreate(email: Email(EmailAddress.MaxLength + 1))).IsValid);
        Assert.False(_updateContact.Validate(ContactUpdate(email: Email(EmailAddress.MaxLength + 1))).IsValid);
    }

    [Fact]
    public void Contact_PhoneAtMax_Passes_AndOverMax_Fails()
    {
        Assert.True(_createContact.Validate(ContactCreate(phone: Phone(PhoneNumber.MaxLength))).IsValid);
        Assert.True(_updateContact.Validate(ContactUpdate(phone: Phone(PhoneNumber.MaxLength))).IsValid);

        Assert.False(_createContact.Validate(ContactCreate(phone: Phone(PhoneNumber.MaxLength + 1))).IsValid);
        Assert.False(_updateContact.Validate(ContactUpdate(phone: Phone(PhoneNumber.MaxLength + 1))).IsValid);
    }

    [Fact]
    public void Contact_WhatsappAndEmergency_OverMax_Fail()
    {
        var tooLong = Phone(PhoneNumber.MaxLength + 1);

        Assert.False(_createContact.Validate(ContactCreate(whatsapp: tooLong)).IsValid);
        Assert.False(_createContact.Validate(ContactCreate(emergency: tooLong)).IsValid);
        Assert.False(_updateContact.Validate(ContactUpdate(whatsapp: tooLong)).IsValid);
        Assert.False(_updateContact.Validate(ContactUpdate(emergency: tooLong)).IsValid);
    }

    // A length failure must read as a length failure. Before this change an over-length address was reported
    // as malformed, which sends the submitter hunting for a typo in a perfectly well-formed value.
    [Fact]
    public void Contact_OverLongEmail_ReportsLength_NotFormat()
    {
        var result = _createContact.Validate(ContactCreate(email: Email(EmailAddress.MaxLength + 1)));

        var message = Assert.Single(
                result.Errors, e => e.PropertyName == $"Contacts[0].{nameof(CreateContactItem.Email)}")
            .ErrorMessage;

        Assert.DoesNotContain("format", message, StringComparison.OrdinalIgnoreCase);
    }

    // ── Partner ──────────────────────────────────────────────────────────────

    private CreatePartnerCommand PartnerCreate(
        string? email = null, string? phone = null, string? website = null, string? line1 = null,
        string? line2 = null, string? state = null, string? postalCode = null) =>
        new(
            Name: "Acme",
            PartnerTypeId: Guid.NewGuid(),
            Email: email ?? "hi@acme.org",
            Phone: phone ?? "+61400000000",
            Website: website,
            AddressLine1: line1 ?? "1 King St",
            AddressLine2: line2,
            AddressCityId: Guid.NewGuid(),
            AddressState: state,
            AddressPostalCode: postalCode,
            AddressCountryId: Guid.NewGuid());

    private UpdatePartnerCommand PartnerUpdate(
        string? email = null, string? phone = null, string? website = null, string? line1 = null,
        string? line2 = null, string? state = null, string? postalCode = null) =>
        new(
            Id: Guid.NewGuid(),
            Name: "Acme",
            PartnerTypeId: Guid.NewGuid(),
            Email: email ?? "hi@acme.org",
            Phone: phone ?? "+61400000000",
            Website: website,
            AddressLine1: line1 ?? "1 King St",
            AddressLine2: line2,
            AddressCityId: Guid.NewGuid(),
            AddressState: state,
            AddressPostalCode: postalCode,
            AddressCountryId: Guid.NewGuid());

    [Fact]
    public void Partner_EmailAndPhone_AtMax_Pass_AndOverMax_Fail()
    {
        Assert.True(_createPartner.Validate(
            PartnerCreate(email: Email(EmailAddress.MaxLength), phone: Phone(PhoneNumber.MaxLength))).IsValid);
        Assert.True(_updatePartner.Validate(
            PartnerUpdate(email: Email(EmailAddress.MaxLength), phone: Phone(PhoneNumber.MaxLength))).IsValid);

        Assert.False(_createPartner.Validate(PartnerCreate(email: Email(EmailAddress.MaxLength + 1))).IsValid);
        Assert.False(_createPartner.Validate(PartnerCreate(phone: Phone(PhoneNumber.MaxLength + 1))).IsValid);
        Assert.False(_updatePartner.Validate(PartnerUpdate(email: Email(EmailAddress.MaxLength + 1))).IsValid);
        Assert.False(_updatePartner.Validate(PartnerUpdate(phone: Phone(PhoneNumber.MaxLength + 1))).IsValid);
    }

    [Fact]
    public void Partner_Website_AtMax_Passes_AndOverMax_Fails()
    {
        Assert.True(_createPartner.Validate(PartnerCreate(website: Text(PartnerAggregate.MaxWebsiteLength))).IsValid);
        Assert.True(_updatePartner.Validate(PartnerUpdate(website: Text(PartnerAggregate.MaxWebsiteLength))).IsValid);

        Assert.False(_createPartner.Validate(
            PartnerCreate(website: Text(PartnerAggregate.MaxWebsiteLength + 1))).IsValid);
        Assert.False(_updatePartner.Validate(
            PartnerUpdate(website: Text(PartnerAggregate.MaxWebsiteLength + 1))).IsValid);
    }

    [Fact]
    public void Partner_AddressFields_AtMax_Pass()
    {
        // No city case: the city is a catalogue reference (Guid) now, so it has no length to cap.
        var command = PartnerCreate(
            line1: Text(Address.MaxLineLength),
            line2: Text(Address.MaxLineLength),
            state: Text(Address.MaxPlaceNameLength),
            postalCode: Text(Address.MaxPostalCodeLength));

        Assert.True(_createPartner.Validate(command).IsValid);
    }

    // Asserted per field rather than per aggregate: a rule pointed at the wrong constant would still reject
    // something, and a per-aggregate assertion would not notice.
    [Fact]
    public void Partner_AddressFields_OverMax_FailNamingTheField()
    {
        var line = Text(Address.MaxLineLength + 1);
        var place = Text(Address.MaxPlaceNameLength + 1);
        var postal = Text(Address.MaxPostalCodeLength + 1);

        Assert.True(HasErrorFor(
            _createPartner.Validate(PartnerCreate(line1: line)), nameof(CreatePartnerCommand.AddressLine1)));
        Assert.True(HasErrorFor(
            _createPartner.Validate(PartnerCreate(line2: line)), nameof(CreatePartnerCommand.AddressLine2)));
        // No city case here or below: AddressCityId is a Guid reference and a Guid has no length.
        Assert.True(HasErrorFor(
            _createPartner.Validate(PartnerCreate(state: place)), nameof(CreatePartnerCommand.AddressState)));
        Assert.True(HasErrorFor(
            _createPartner.Validate(PartnerCreate(postalCode: postal)),
            nameof(CreatePartnerCommand.AddressPostalCode)));

        Assert.True(HasErrorFor(
            _updatePartner.Validate(PartnerUpdate(line1: line)), nameof(UpdatePartnerCommand.AddressLine1)));
        Assert.True(HasErrorFor(
            _updatePartner.Validate(PartnerUpdate(line2: line)), nameof(UpdatePartnerCommand.AddressLine2)));
        Assert.True(HasErrorFor(
            _updatePartner.Validate(PartnerUpdate(state: place)), nameof(UpdatePartnerCommand.AddressState)));
        Assert.True(HasErrorFor(
            _updatePartner.Validate(PartnerUpdate(postalCode: postal)),
            nameof(UpdatePartnerCommand.AddressPostalCode)));
    }
}
