using FluentValidation.Results;
using Talim.Erp.Srm.Application.Features.Contacts.Commands.UpdateContact;
using Talim.Erp.Srm.Domain.Contacts.Enums;

namespace Talim.Erp.Srm.Application.UnitTests;

// The update's rules mirror the create's and diverge on one: all three channels are selectable here, where
// create is restricted to Email or Phone. Both accept an absent preferred channel now — an absent value clears
// it rather than being rejected or defaulted.
public class UpdateContactCommandValidatorTests
{
    private readonly UpdateContactCommandValidator _validator = new();

    private static UpdateContactCommand Valid(string? preferredChannel = null) => new(
        Guid.NewGuid(),
        "Amina Yusuf",
        preferredChannel,
        ContactType.Primary.Name,
        "amina@acme.org",
        "+254700000000",
        Guid.NewGuid(),
        Guid.NewGuid());

    private ValidationResult Validate(UpdateContactCommand command) => _validator.Validate(command);

    [Fact]
    public void ValidCommand_Passes()
    {
        Assert.True(Validate(Valid(ContactChannel.Email.Name)).IsValid);
    }

    [Fact]
    public void PreferredChannel_Missing_Passes()
    {
        // Optional now: an absent value clears the preference rather than being rejected or defaulted.
        Assert.True(Validate(Valid(preferredChannel: null)).IsValid);
    }

    [Fact]
    public void PreferredChannel_WhatsApp_Passes()
    {
        // Selectable here, unlike at create: by now a number may exist. Whether it actually does is an
        // invariant across several fields, so the aggregate decides it — not this validator.
        Assert.True(Validate(Valid(ContactChannel.WhatsApp.Name)).IsValid);
    }

    [Fact]
    public void PreferredChannel_Unknown_Fails()
    {
        Assert.False(Validate(Valid("Telepathy")).IsValid);
    }

    [Fact]
    public void Id_Empty_Fails()
    {
        var command = Valid(ContactChannel.Email.Name) with { Id = Guid.Empty };

        var result = Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateContactCommand.Id));
    }

    [Fact]
    public void Email_Malformed_Fails()
    {
        var command = Valid(ContactChannel.Email.Name) with { Email = "nope" };

        Assert.False(Validate(command).IsValid);
    }

    [Fact]
    public void LanguageIds_ContainingEmpty_Fails()
    {
        var command = Valid(ContactChannel.Email.Name) with { LanguageIds = [Guid.Empty] };

        Assert.False(Validate(command).IsValid);
    }

    // Mirrors the create validator's rules: CountryId and CityId are both optional, and absent stays legal
    // for either. A supplied Guid.Empty is still rejected here, naming the field. A CityId also requires a
    // CountryId — the presence relationship below.

    [Fact]
    public void Location_BothAbsent_Passes()
    {
        var command = Valid(ContactChannel.Email.Name) with { CountryId = null, CityId = null };

        Assert.True(Validate(command).IsValid);
    }

    [Fact]
    public void Location_CountryOnly_Passes()
    {
        var command = Valid(ContactChannel.Email.Name) with { CountryId = Guid.NewGuid(), CityId = null };

        Assert.True(Validate(command).IsValid);
    }

    [Fact]
    public void CityId_PresentWithoutCountryId_Fails()
    {
        var command = Valid(ContactChannel.Email.Name) with { CountryId = null, CityId = Guid.NewGuid() };

        var result = Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateContactCommand.CityId));
    }

    [Fact]
    public void CountryId_Absent_Passes()
    {
        var command = Valid(ContactChannel.Email.Name) with { CountryId = null, CityId = null };

        Assert.True(Validate(command).IsValid);
    }

    [Fact]
    public void CountryId_Empty_Fails_NamingTheField()
    {
        var command = Valid(ContactChannel.Email.Name) with { CountryId = Guid.Empty, CityId = null };

        var result = Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateContactCommand.CountryId));
    }

    [Fact]
    public void CityId_Empty_Fails_NamingTheField()
    {
        var command = Valid(ContactChannel.Email.Name) with { CountryId = Guid.NewGuid(), CityId = Guid.Empty };

        var result = Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateContactCommand.CityId));
    }

    [Fact]
    public void PartnerId_Absent_Passes()
    {
        var command = Valid(ContactChannel.Email.Name) with { PartnerId = null };

        Assert.True(Validate(command).IsValid);
    }

    [Fact]
    public void PartnerId_Empty_Fails_NamingTheField()
    {
        // Without this an all-zeros PartnerId reaches the foreign key at commit and surfaces as a 500, where
        // every sibling id rule (CountryId, CityId) already produces a named 400 here instead.
        var command = Valid(ContactChannel.Email.Name) with { PartnerId = Guid.Empty };

        var result = Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(UpdateContactCommand.PartnerId));
    }
}
