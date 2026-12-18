using Ardalis.GuardClauses;
using Talim.Erp.SharedKernel.ValueObjects;

namespace Talim.Erp.Srm.Domain.Partners.ValueObjects;

/// <summary>
/// A partner's bank account. Immutable value object held as a child of the Partner aggregate
/// (serialized to jsonb). The "one official account" rule (the account designated in the MOU) is
/// enforced by the aggregate, not here.
/// </summary>
public sealed class BankAccount : ValueObject
{
    private BankAccount(
        string accountNo,
        string accountName,
        string bankName,
        string? branch,
        string? address,
        string? swiftCode,
        string? iban,
        string currency,
        bool isOfficial)
    {
        AccountNo = accountNo;
        AccountName = accountName;
        BankName = bankName;
        Branch = branch;
        Address = address;
        SwiftCode = swiftCode;
        Iban = iban;
        Currency = currency;
        IsOfficial = isOfficial;
    }

    public string AccountNo { get; }
    public string AccountName { get; }
    public string BankName { get; }
    public string? Branch { get; }
    public string? Address { get; }
    public string? SwiftCode { get; }
    public string? Iban { get; }
    public string Currency { get; }
    public bool IsOfficial { get; }

    public static BankAccount Create(
        string accountNo,
        string accountName,
        string bankName,
        string? branch = null,
        string? address = null,
        string? swiftCode = null,
        string? iban = null,
        string currency = "AUD",
        bool isOfficial = false)
    {
        Guard.Against.NullOrWhiteSpace(accountNo);
        Guard.Against.NullOrWhiteSpace(accountName);
        Guard.Against.NullOrWhiteSpace(bankName);
        Guard.Against.NullOrWhiteSpace(currency);

        return new BankAccount(
            accountNo.Trim(),
            accountName.Trim(),
            bankName.Trim(),
            Normalize(branch),
            Normalize(address),
            Normalize(swiftCode),
            Normalize(iban),
            currency.Trim().ToUpperInvariant(),
            isOfficial);

        static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    /// <summary>Returns a copy with the official flag set to <paramref name="isOfficial"/>.</summary>
    public BankAccount WithOfficial(bool isOfficial) =>
        new(AccountNo, AccountName, BankName, Branch, Address, SwiftCode, Iban, Currency, isOfficial);

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return AccountNo;
        yield return AccountName;
        yield return BankName;
        yield return Branch;
        yield return Address;
        yield return SwiftCode;
        yield return Iban;
        yield return Currency;
        yield return IsOfficial;
    }
}
