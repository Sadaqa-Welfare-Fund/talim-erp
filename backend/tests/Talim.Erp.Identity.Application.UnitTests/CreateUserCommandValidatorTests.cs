using Talim.Erp.Identity.Application.Features.Users.Commands.CreateUser;

namespace Talim.Erp.Identity.Application.UnitTests;

public sealed class CreateUserCommandValidatorTests
{
    private static readonly CreateUserCommandValidator Validator = new();

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-an-email")]
    [InlineData("ana@")]
    public void Rejects_an_invalid_email(string email)
    {
        var result = Validator.Validate(new CreateUserCommand(email, "Ana Souza", null));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateUserCommand.Email));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Rejects_a_missing_display_name(string displayName)
    {
        var result = Validator.Validate(new CreateUserCommand("ana@org.au", displayName, null));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateUserCommand.DisplayName));
    }

    [Fact]
    public void Accepts_a_null_temporary_password()
    {
        // Null is the standard credential-less create, not an omission to be flagged.
        var result = Validator.Validate(new CreateUserCommand("ana@org.au", "Ana Souza", null));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Rejects_a_temporary_password_that_is_present_but_too_short()
    {
        var result = Validator.Validate(new CreateUserCommand("ana@org.au", "Ana Souza", "short"));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateUserCommand.TemporaryPassword));
    }

    [Fact]
    public void Accepts_a_long_enough_temporary_password()
    {
        var result = Validator.Validate(new CreateUserCommand("ana@org.au", "Ana Souza", "Passw0rd!"));

        Assert.True(result.IsValid);
    }
}
