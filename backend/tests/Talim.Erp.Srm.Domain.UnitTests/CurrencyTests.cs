using Talim.Erp.Srm.Domain.Catalogues.Currencies.Aggregates;

namespace Talim.Erp.Srm.Domain.UnitTests;

public class CurrencyTests
{
    [Fact]
    public void Create_UppercasesAndTrimsCode()
    {
        var c = Currency.Create(" usd ", "US Dollar");
        Assert.Equal("USD", c.Code);
        Assert.Equal("US Dollar", c.Name);
        Assert.True(c.IsActive);
    }

    [Theory]
    [InlineData("US")]
    [InlineData("USDD")]
    [InlineData("US1")]
    [InlineData("")]
    public void Create_InvalidCode_Throws(string code)
    {
        Assert.ThrowsAny<ArgumentException>(() => Currency.Create(code, "Name"));
    }

    [Fact]
    public void Update_ReplacesFields()
    {
        var c = Currency.Create("usd", "US Dollar");
        c.Update("aud", "Australian Dollar", isActive: false);
        Assert.Equal("AUD", c.Code);
        Assert.Equal("Australian Dollar", c.Name);
        Assert.False(c.IsActive);
    }
}
