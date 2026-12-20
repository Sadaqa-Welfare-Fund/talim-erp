using Talim.Erp.SharedKernel.ValueObjects;

namespace Talim.Erp.SharedKernel.UnitTests.ValueObjects;

// These types used to check format only. Both regexes are unbounded in length — EmailAddress matches
// ^[^@\s]+@[^@\s]+\.[^@\s]+$ and PhoneNumber's trailing [-\s\./0-9]* accepts any number of characters — so a
// well-formed value of arbitrary size constructed happily and then failed at INSERT against varchar(256)/(64),
// surfacing as an unhandled 500. Length is now part of validity, and these pin both sides of each boundary.
public class ValueObjectLengthBoundsTests
{
    private static string EmailOfLength(int length)
    {
        const string suffix = "@example.com";
        return new string('a', length - suffix.Length) + suffix;
    }

    private static string PhoneOfLength(int length) => "+" + new string('0', length - 1);

    [Fact]
    public void Email_AtMaxLength_IsAccepted()
    {
        var input = EmailOfLength(EmailAddress.MaxLength);

        Assert.True(EmailAddress.TryCreate(input, out var email));
        Assert.Equal(EmailAddress.MaxLength, email.Value.Length);
    }

    [Fact]
    public void Email_OverMaxLength_IsRejectedDespiteValidFormat()
    {
        var input = EmailOfLength(EmailAddress.MaxLength + 1);

        // Well-formed on purpose: the point is that format alone no longer decides.
        Assert.Matches(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", input);
        Assert.False(EmailAddress.TryCreate(input, out _));
    }

    [Fact]
    public void Email_Create_ThrowsOnOverMaxLength()
    {
        Assert.ThrowsAny<ArgumentException>(() => EmailAddress.Create(EmailOfLength(EmailAddress.MaxLength + 1)));
    }

    [Fact]
    public void Phone_AtMaxLength_IsAccepted()
    {
        var input = PhoneOfLength(PhoneNumber.MaxLength);

        Assert.True(PhoneNumber.TryCreate(input, out var phone));
        Assert.Equal(PhoneNumber.MaxLength, phone.Value.Length);
    }

    [Fact]
    public void Phone_OverMaxLength_IsRejectedDespiteValidFormat()
    {
        Assert.False(PhoneNumber.TryCreate(PhoneOfLength(PhoneNumber.MaxLength + 1), out _));
    }

    [Fact]
    public void Phone_Create_ThrowsOnOverMaxLength()
    {
        Assert.ThrowsAny<ArgumentException>(() => PhoneNumber.Create(PhoneOfLength(PhoneNumber.MaxLength + 1)));
    }

    // Address has no TryCreate — it throws, and this change kept that shape rather than introducing a second
    // construction idiom. What matters is that length is guarded at all, on every field that has a column.
    [Theory]
    [InlineData("line1")]
    [InlineData("line2")]
    [InlineData("state")]
    [InlineData("postalCode")]
    public void Address_OverMaxLength_Throws(string field)
    {
        var country = Guid.NewGuid();
        var line = new string('a', Address.MaxLineLength + 1);
        var place = new string('a', Address.MaxPlaceNameLength + 1);
        var postal = new string('a', Address.MaxPostalCodeLength + 1);

        // The city left this test when it became a catalogue reference — a Guid has no length to bound.
        var city = Guid.NewGuid();

        Assert.ThrowsAny<ArgumentException>(() => field switch
        {
            "line1" => Address.Create(line, null, city, null, null, country),
            "line2" => Address.Create("1 King St", line, city, null, null, country),
            "state" => Address.Create("1 King St", null, city, place, null, country),
            "postalCode" => Address.Create("1 King St", null, city, null, postal, country),
            _ => throw new ArgumentOutOfRangeException(nameof(field), field, "Unknown field"),
        });
    }

    [Fact]
    public void Address_AtMaxLength_IsAccepted()
    {
        var address = Address.Create(
            new string('a', Address.MaxLineLength),
            new string('b', Address.MaxLineLength),
            Guid.NewGuid(),
            new string('d', Address.MaxPlaceNameLength),
            new string('e', Address.MaxPostalCodeLength),
            Guid.NewGuid());

        Assert.Equal(Address.MaxLineLength, address.Line1.Length);
        Assert.Equal(Address.MaxPostalCodeLength, address.PostalCode!.Length);
    }
}
