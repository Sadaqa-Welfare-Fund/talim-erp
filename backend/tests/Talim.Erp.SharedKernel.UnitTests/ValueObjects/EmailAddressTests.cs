using Talim.Erp.SharedKernel.ValueObjects;

namespace Talim.Erp.SharedKernel.UnitTests.ValueObjects;

public class EmailAddressTests
{
    [Theory]
    [InlineData("user@example.com")]
    [InlineData("USER@Example.org")]
    public void Create_ReturnsValueObject_WhenFormatValid(string input)
    {
        var email = EmailAddress.Create(input);

        Assert.Equal(input.Trim(), email.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("invalid-email")]
    public void Create_Throws_WhenInvalid(string? input)
    {
        Assert.ThrowsAny<ArgumentException>(() => EmailAddress.Create(input!));
    }

    [Fact]
    public void TryCreate_ReturnsTrueAndValueObject_WhenValid()
    {
        var ok = EmailAddress.TryCreate("user@example.com", out var email);

        Assert.True(ok);
        Assert.NotNull(email);
        Assert.Equal("user@example.com", email!.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("invalid-email")]
    public void TryCreate_ReturnsFalseAndNull_WhenInvalid(string? input)
    {
        var ok = EmailAddress.TryCreate(input, out var email);

        Assert.False(ok);
        Assert.Null(email);
    }
}


