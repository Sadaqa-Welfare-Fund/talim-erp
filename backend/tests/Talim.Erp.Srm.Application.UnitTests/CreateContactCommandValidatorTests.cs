using FluentValidation.Results;
using Talim.Erp.Srm.Application.Features.Contacts.Commands.CreateContact;
using Talim.Erp.Srm.Domain.Contacts.Enums;

namespace Talim.Erp.Srm.Application.UnitTests;

// Stateless rules only: format, closed-set membership, required-when-present. Reference existence is a
// database question and lives in the handler.
public class CreateContactCommandValidatorTests
{
    private readonly CreateContactCommandValidator _validator = new();

    // One valid entry. The command-level helper below wraps this in the envelope so the file's existing tests
    // — all written against a single contact — need only their construction line touched, never their
    // assertions.
    private static CreateContactItem ValidItem(
        string? preferredChannel = null,
        string? email = null,
        string? contactType = null,
        Guid? countryId = null,
        Guid? cityId = null,
        IReadOnlyList<Guid>? languageIds = null) =>
        new(
            "Amina Yusuf",
            contactType ?? ContactType.Primary.Name,
            email ?? "amina@acme.org",
            "+254700000000",
            countryId ?? Guid.NewGuid(),
            cityId ?? Guid.NewGuid(),
            PreferredChannel: preferredChannel,
            LanguageIds: languageIds);

    private static CreateContactCommand Valid(
        string? preferredChannel = null,
        string? email = null,
        string? contactType = null,
        Guid? countryId = null,
        Guid? cityId = null,
        IReadOnlyList<Guid>? languageIds = null) =>
        new([ValidItem(preferredChannel, email, contactType, countryId, cityId, languageIds)]);

    private ValidationResult Validate(CreateContactCommand command) => _validator.Validate(command);

    [Fact]
    public void ValidCommand_Passes()
    {
        Assert.True(Validate(Valid()).IsValid);
    }

    [Fact]
    public void PreferredChannel_Omitted_Passes()
    {
        // Absent is a legitimate state now — the contact is simply born with no preference.
        Assert.True(Validate(Valid(preferredChannel: null)).IsValid);
    }

    [Theory]
    [InlineData("Email")]
    [InlineData("Phone")]
    public void PreferredChannel_BirthChannels_Pass(string channel)
    {
        Assert.True(Validate(Valid(preferredChannel: channel)).IsValid);
    }

    [Fact]
    public void PreferredChannel_WhatsApp_Fails()
    {
        // The validator is what produces the 400; the factory's guard is the backstop for a caller that skips
        // the pipeline. A newborn contact carries no WhatsApp number.
        var result = Validate(Valid(preferredChannel: ContactChannel.WhatsApp.Name));

        Assert.False(result.IsValid);
        // Indexed against the entry's position now that the rule runs through RuleForEach — "Contacts[0]." is
        // the position a single-item batch always occupies.
        Assert.Contains(result.Errors, e => e.PropertyName == $"Contacts[0].{nameof(CreateContactItem.PreferredChannel)}");
    }

    [Fact]
    public void PreferredChannel_UnknownName_Fails()
    {
        Assert.False(Validate(Valid(preferredChannel: "Telepathy")).IsValid);
    }

    [Fact]
    public void Email_Malformed_Fails()
    {
        var result = Validate(Valid(email: "not-an-email"));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == $"Contacts[0].{nameof(CreateContactItem.Email)}");
    }

    [Fact]
    public void ContactType_Unknown_Fails()
    {
        var result = Validate(Valid(contactType: "Wizard"));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == $"Contacts[0].{nameof(CreateContactItem.ContactType)}");
    }

    // CountryId and CityId are both optional now. Absent stays legal for either. A supplied Guid.Empty is
    // still rejected here, naming the field — that enforcement was never meant to move to the aggregate's
    // guard, only the plain "required" rule was meant to go. The validator also owns the presence
    // relationship between the two fields: a city cannot be recorded without a country.

    [Fact]
    public void Location_BothAbsent_Passes()
    {
        var command = new CreateContactCommand([ValidItem() with { CountryId = null, CityId = null }]);

        Assert.True(Validate(command).IsValid);
    }

    [Fact]
    public void Location_CountryOnly_Passes()
    {
        var command = new CreateContactCommand([ValidItem() with { CountryId = Guid.NewGuid(), CityId = null }]);

        Assert.True(Validate(command).IsValid);
    }

    [Fact]
    public void CityId_PresentWithoutCountryId_Fails()
    {
        var command = new CreateContactCommand([ValidItem() with { CountryId = null, CityId = Guid.NewGuid() }]);

        var result = Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == $"Contacts[0].{nameof(CreateContactItem.CityId)}");
    }

    [Fact]
    public void CountryId_Absent_Passes()
    {
        var command = new CreateContactCommand([ValidItem() with { CountryId = null, CityId = null }]);

        Assert.True(Validate(command).IsValid);
    }

    [Fact]
    public void CountryId_Empty_Fails_NamingTheField()
    {
        var command = new CreateContactCommand([ValidItem() with { CountryId = Guid.Empty, CityId = null }]);

        var result = Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == $"Contacts[0].{nameof(CreateContactItem.CountryId)}");
    }

    [Fact]
    public void CityId_Empty_Fails_NamingTheField()
    {
        var command = new CreateContactCommand([ValidItem() with { CountryId = Guid.NewGuid(), CityId = Guid.Empty }]);

        var result = Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == $"Contacts[0].{nameof(CreateContactItem.CityId)}");
    }

    [Fact]
    public void PartnerId_Absent_Passes()
    {
        var command = new CreateContactCommand([ValidItem() with { PartnerId = null }]);

        Assert.True(Validate(command).IsValid);
    }

    [Fact]
    public void PartnerId_Empty_Fails_NamingTheField()
    {
        // Without this an all-zeros PartnerId reaches the foreign key at commit and surfaces as a 500, where
        // every sibling id rule (CountryId, CityId) already produces a named 400 here instead.
        var command = new CreateContactCommand([ValidItem() with { PartnerId = Guid.Empty }]);

        var result = Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == $"Contacts[0].{nameof(CreateContactItem.PartnerId)}");
    }

    [Fact]
    public void LanguageIds_ContainingEmpty_Fails()
    {
        // Without this the empty id reaches the join table's foreign key and fails at insert — the handler's
        // existence check skips empty ids rather than rejecting them.
        Assert.False(Validate(Valid(languageIds: [Guid.NewGuid(), Guid.Empty])).IsValid);
    }

    // Batch-level rules: the envelope itself, plus the cap and the duplicate-email rule that only matter above
    // one entry (further down, alongside the tests that specifically exercise them).

    [Fact]
    public void An_empty_batch_is_rejected()
    {
        var result = Validate(new CreateContactCommand([]));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateContactCommand.Contacts));
    }

    [Fact]
    public void A_null_contacts_list_is_rejected_without_throwing()
    {
        var result = Validate(new CreateContactCommand(null!));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void An_invalid_entry_reports_against_its_position()
    {
        // The whole reason the child validator is applied through RuleForEach: on a form of several rows,
        // "invalid email address" with no index cannot be placed on the row that caused it.
        var command = new CreateContactCommand([ValidItem() with { Email = "not-an-email" }]);

        var result = Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == "Contacts[0].Email");
    }

    [Fact]
    public void Fifty_contacts_are_accepted_and_fifty_one_are_not()
    {
        Assert.True(Validate(new CreateContactCommand([.. Enumerable.Range(0, 50).Select(Item)])).IsValid);

        var tooMany = Validate(new CreateContactCommand([.. Enumerable.Range(0, 51).Select(Item)]));
        Assert.False(tooMany.IsValid);
        Assert.Contains(tooMany.Errors, e => e.PropertyName == nameof(CreateContactCommand.Contacts));

        // Distinct emails, so the duplicate rule cannot be what fails the 51 case.
        static CreateContactItem Item(int i) =>
            ValidItem() with { Name = $"Person {i}", Email = $"person{i}@acme.org" };
    }

    [Fact]
    public void The_same_email_twice_in_one_submission_is_rejected_naming_it()
    {
        var command = new CreateContactCommand([
            ValidItem() with { Name = "A", Email = "same@acme.org" },
            ValidItem() with { Name = "B", Email = "other@acme.org" },
            ValidItem() with { Name = "C", Email = "same@acme.org" },
        ]);

        var result = Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.ErrorMessage.Contains("same@acme.org"));
        // "an email is repeated" on a twenty-row payload leaves the client to find which.
        Assert.DoesNotContain(result.Errors, e => e.ErrorMessage.Contains("other@acme.org"));
    }

    [Fact]
    public void Differently_cased_copies_of_the_same_mailbox_are_rejected_as_a_duplicate()
    {
        // Amina@acme.org and amina@acme.org name the same mailbox — the rule compares case-insensitively.
        var command = new CreateContactCommand([
            ValidItem() with { Name = "A", Email = "Amina@acme.org" },
            ValidItem() with { Name = "B", Email = "amina@acme.org" },
        ]);

        var result = Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.ErrorMessage.Contains("Amina@acme.org", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Several_valid_contacts_pass()
    {
        var command = new CreateContactCommand([
            ValidItem() with { Name = "A", Email = "a@acme.org" },
            ValidItem() with { Name = "B", Email = "b@acme.org" },
        ]);

        Assert.True(Validate(command).IsValid);
    }

    [Fact]
    public void A_null_contacts_property_produces_exactly_one_message()
    {
        // WithMessage binds to the rule before it. With a single trailing message the null case failed both
        // NotNull and NotEmpty, answering with the custom text AND FluentValidation's default, which names the
        // internal property back at the caller.
        var result = Validate(new CreateContactCommand(null!));

        var errors = result.Errors
            .Where(e => e.PropertyName == nameof(CreateContactCommand.Contacts))
            .ToList();

        Assert.Single(errors);
        Assert.Equal("A submission must carry at least one contact.", errors[0].ErrorMessage);
    }

    [Fact]
    public void An_empty_contacts_list_produces_exactly_one_message()
    {
        var result = Validate(new CreateContactCommand([]));

        var errors = result.Errors
            .Where(e => e.PropertyName == nameof(CreateContactCommand.Contacts))
            .ToList();

        Assert.Single(errors);
        Assert.Equal("A submission must carry at least one contact.", errors[0].ErrorMessage);
    }
}
