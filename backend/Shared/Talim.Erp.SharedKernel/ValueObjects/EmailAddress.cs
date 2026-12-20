using Ardalis.GuardClauses;
using System.Text.RegularExpressions;

namespace Talim.Erp.SharedKernel.ValueObjects;

public sealed class EmailAddress : ValueObject
{
    private static readonly Regex EmailRegex = new(
        @"^[^@\s]+@[^@\s]+\.[^@\s]+$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>Bounds the stored value. Length is part of validity, not a storage detail: the regex places no
    /// limit on length, so without this a well-formed address of any size would construct fine and then fail at
    /// insert. Every column mapping this type reads this constant rather than repeating the number.</summary>
    public const int MaxLength = 256;

    private EmailAddress(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static EmailAddress Create(string value)
    {
        Guard.Against.NullOrWhiteSpace(value);

        // Delegates to TryCreate so the throwing and non-throwing paths cannot disagree about what is valid.
        if (!TryCreate(value, out var result))
        {
            throw new ArgumentException("Invalid email address format or length", nameof(value));
        }

        return result;
    }

    /// <summary>
    /// The single source of truth for the email format and length. Returns <c>false</c> for null/blank input,
    /// a format mismatch, or a value longer than <see cref="MaxLength"/>; <c>true</c> with the constructed
    /// value object otherwise. Validators call this instead of copying the regex.
    /// </summary>
    public static bool TryCreate(string? value, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out EmailAddress? result)
    {
        result = null;

        if (string.IsNullOrWhiteSpace(value) || !EmailRegex.IsMatch(value))
        {
            return false;
        }

        var trimmed = value.Trim();

        // Measured against the trimmed value, because that is what gets stored.
        if (trimmed.Length > MaxLength)
        {
            return false;
        }

        result = new EmailAddress(trimmed);
        return true;
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Value;
    }

    public override string ToString() => Value;
}


