using Ardalis.GuardClauses;
using System.Text.RegularExpressions;

namespace Talim.Erp.SharedKernel.ValueObjects;

public sealed class PhoneNumber : ValueObject
{
    private static readonly Regex PhoneRegex = new(
        @"^[+]*[(]{0,1}[0-9]{1,4}[)]{0,1}[-\s\./0-9]*$",
        RegexOptions.Compiled);

    /// <summary>Bounds the stored value. Length is part of validity, not a storage detail: the regex ends in an
    /// unbounded character class, so without this a well-formed number of any size would construct fine and then
    /// fail at insert. Every column mapping this type reads this constant rather than repeating the number.</summary>
    public const int MaxLength = 64;

    private PhoneNumber(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static PhoneNumber Create(string value)
    {
        Guard.Against.NullOrWhiteSpace(value);

        // Delegates to TryCreate so the throwing and non-throwing paths cannot disagree about what is valid.
        if (!TryCreate(value, out var result))
        {
            throw new ArgumentException("Invalid phone number format or length", nameof(value));
        }

        return result;
    }

    /// <summary>
    /// The single source of truth for the phone format and length. Returns <c>false</c> for null/blank input,
    /// a format mismatch, or a value longer than <see cref="MaxLength"/>; <c>true</c> with the constructed
    /// value object otherwise. Validators call this instead of copying the regex.
    /// </summary>
    public static bool TryCreate(string? value, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out PhoneNumber? result)
    {
        result = null;

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var trimmed = value.Trim();

        if (!PhoneRegex.IsMatch(trimmed) || trimmed.Length > MaxLength)
        {
            return false;
        }

        result = new PhoneNumber(trimmed);
        return true;
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Value;
    }

    public override string ToString() => Value;
}


