using Talim.Erp.SharedKernel.ValueObjects;

namespace Talim.Erp.SharedKernel.UnitTests.ValueObjects;

public class PhoneNumberTests
{
    [Theory]
    [InlineData("+61400000000")]
    [InlineData(" +61 400 000 000 ")]
    public void Create_ReturnsValueObject_WhenFormatValid(string input)
    {
        var phone = PhoneNumber.Create(input);

        Assert.Equal(input.Trim(), phone.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-phone")]
    public void Create_Throws_WhenInvalid(string? input)
    {
        Assert.ThrowsAny<ArgumentException>(() => PhoneNumber.Create(input!));
    }

    [Fact]
    public void TryCreate_ReturnsTrueAndValueObject_WhenValid()
    {
        var ok = PhoneNumber.TryCreate("+61400000000", out var phone);

        Assert.True(ok);
        Assert.NotNull(phone);
        Assert.Equal("+61400000000", phone!.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-a-phone")]
    public void TryCreate_ReturnsFalseAndNull_WhenInvalid(string? input)
    {
        var ok = PhoneNumber.TryCreate(input, out var phone);

        Assert.False(ok);
        Assert.Null(phone);
    }
}
