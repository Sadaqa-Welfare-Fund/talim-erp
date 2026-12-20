using Talim.Erp.Srm.Domain.Partners;
using Talim.Erp.Srm.Domain.Partners.ValueObjects;

namespace Talim.Erp.Srm.Domain.UnitTests;

public class BankAccountTests
{
    [Fact]
    public void Create_NormalizesAndDefaults()
    {
        var account = BankAccount.Create("  111  ", " Acme ", " NAB ", currency: "aud");

        Assert.Equal("111", account.AccountNo);
        Assert.Equal("Acme", account.AccountName);
        Assert.Equal("NAB", account.BankName);
        Assert.Equal("AUD", account.Currency);
        Assert.False(account.IsOfficial);
    }

    [Theory]
    [InlineData("", "Acme", "NAB")]
    [InlineData("111", "", "NAB")]
    [InlineData("111", "Acme", "")]
    public void Create_RejectsMissingRequiredFields(string accountNo, string accountName, string bankName)
    {
        Assert.Throws<ArgumentException>(() => BankAccount.Create(accountNo, accountName, bankName));
    }

    [Fact]
    public void WithOfficial_ReturnsCopyWithFlagChanged()
    {
        var account = BankAccount.Create("111", "Acme", "NAB", isOfficial: false);

        var official = account.WithOfficial(true);

        Assert.False(account.IsOfficial);
        Assert.True(official.IsOfficial);
        Assert.Equal(account.AccountNo, official.AccountNo);
    }

    [Fact]
    public void Equality_IsByValue()
    {
        var a = BankAccount.Create("111", "Acme", "NAB");
        var b = BankAccount.Create("111", "Acme", "NAB");

        Assert.Equal(a, b);
    }
}
