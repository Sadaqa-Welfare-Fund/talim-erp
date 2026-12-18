using Ardalis.GuardClauses;

namespace Talim.Erp.SharedKernel.ValueObjects;

/// <summary>
/// A postal address. <see cref="CountryId"/> and <see cref="CityId"/> are references-by-id to Country and
/// City catalogue rows (the FKs are declared by the owning module's persistence config); they carry no
/// compile-time dependency on the catalogue types, keeping this value object free of module coupling.
/// Whether the city belongs to the country is the consuming handler's coherence check — a value object
/// cannot see the catalogue.
/// <para>
/// <see cref="Line1"/> and <see cref="CountryId"/> are the required anchor; <see cref="CityId"/> is optional,
/// along with the state and the postal code. The rule is one-directional: a city requires its country — which
/// holds by construction here, because the country is never absent — while a country with no city is a
/// legitimate partial address. The address as a whole is optional too, but it is absent-or-anchored rather
/// than a bag of loose parts, so "no address" and "an address nobody finished" stay distinguishable.
/// </para>
/// </summary>
public sealed class Address : ValueObject
{
    /// <summary>Bounds <see cref="Line1"/> and <see cref="Line2"/>, which share a width because they are the
    /// same kind of value — a street line — not by coincidence. The owning module's column mappings read these
    /// constants rather than repeating the numbers.</summary>
    public const int MaxLineLength = 200;

    /// <summary>Bounds <see cref="State"/>. (It bounded the free-text city too, until the city became a
    /// catalogue reference — a Guid has no length to bound.)</summary>
    public const int MaxPlaceNameLength = 120;

    /// <summary>Bounds <see cref="PostalCode"/>.</summary>
    public const int MaxPostalCodeLength = 30;

    private Address(string line1, string? line2, Guid? cityId, string? state, string? postalCode, Guid countryId)
    {
        Line1 = line1;
        Line2 = line2;
        CityId = cityId;
        State = state;
        PostalCode = postalCode;
        CountryId = countryId;
    }

    public string Line1 { get; }

    public string? Line2 { get; }

    public Guid? CityId { get; }

    public string? State { get; }

    public string? PostalCode { get; }

    public Guid CountryId { get; }

    public static Address Create(
        string line1,
        string? line2,
        Guid? cityId,
        string? state,
        string? postalCode,
        Guid countryId)
    {
        // Line 1 and the country are the required anchor; the city is optional, and so are the state and the
        // postal code. A city still requires its country, and that holds by construction because the country
        // is never absent.
        Guard.Against.NullOrWhiteSpace(line1);
        Guard.Against.Default(countryId);

        // Length belongs here with the other invariants: a field longer than its column is not a storable
        // address, and guarding only emptiness would let it through to fail at insert instead.
        var normalizedLine1 = line1.Trim();
        var normalizedLine2 = Normalize(line2);
        var normalizedState = Normalize(state);
        var normalizedPostalCode = Normalize(postalCode);

        GuardLength(normalizedLine1, MaxLineLength, nameof(line1));
        GuardLength(normalizedLine2, MaxLineLength, nameof(line2));
        GuardLength(normalizedState, MaxPlaceNameLength, nameof(state));
        GuardLength(normalizedPostalCode, MaxPostalCodeLength, nameof(postalCode));

        return new Address(
            normalizedLine1, normalizedLine2, cityId, normalizedState, normalizedPostalCode, countryId);
    }

    private static void GuardLength(string? value, int maxLength, string parameterName)
    {
        if (value is not null && value.Length > maxLength)
        {
            throw new ArgumentException(
                $"An address {parameterName} may not exceed {maxLength} characters.", parameterName);
        }
    }

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Line1;
        yield return Line2;
        yield return CityId;
        yield return State;
        yield return PostalCode;
        yield return CountryId;
    }

    // The city is a reference now, not prose — composing a Guid into the string would be noise, so the
    // rendered address is the text fields alone; a display layer resolves the city's name like any reference.
    public override string ToString() =>
        string.Join(", ", new[] { Line1, Line2, State, PostalCode }.Where(s => !string.IsNullOrWhiteSpace(s)));
}
