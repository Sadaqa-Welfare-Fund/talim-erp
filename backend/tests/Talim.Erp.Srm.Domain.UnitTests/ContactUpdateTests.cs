using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Domain.Contacts.Enums;

namespace Talim.Erp.Srm.Domain.UnitTests;

// The focused setters are full-replace: what is supplied becomes the complete slice, and an omitted optional
// value clears it. These cover the reference set, which is the one where getting it wrong loses data.
public class ContactUpdateTests
{
    [Fact]
    public void SetLanguages_ReplacesTheWholeSet()
    {
        var kept = Guid.NewGuid();
        var dropped = Guid.NewGuid();
        var added = Guid.NewGuid();

        var contact = ContactTestData.ValidContact();
        contact.SetLanguages([kept, dropped]);

        contact.SetLanguages([kept, added]);

        Assert.Equal(2, contact.LanguageIds.Count);
        Assert.Contains(kept, contact.LanguageIds);
        Assert.Contains(added, contact.LanguageIds);
        Assert.DoesNotContain(dropped, contact.LanguageIds);
    }

    [Fact]
    public void SetLanguages_CollapsesDuplicates()
    {
        var id = Guid.NewGuid();
        var contact = ContactTestData.ValidContact();

        contact.SetLanguages([id, id, id]);

        Assert.Equal(id, Assert.Single(contact.LanguageIds));
    }

    [Fact]
    public void SetLanguages_DropsEmptyIds()
    {
        var real = Guid.NewGuid();
        var contact = ContactTestData.ValidContact();

        contact.SetLanguages([real, Guid.Empty]);

        // An empty id is not a reference: it would surface as a foreign-key failure rather than a validation
        // error, so it never reaches the link rows.
        Assert.Equal(real, Assert.Single(contact.LanguageIds));
    }

    [Fact]
    public void SetLanguages_NullClearsTheSet()
    {
        var contact = ContactTestData.ValidContact();
        contact.SetLanguages([Guid.NewGuid()]);

        contact.SetLanguages(null);

        Assert.Empty(contact.LanguageIds);
    }

    [Fact]
    public void SetLanguages_NavigationAndIdProjectionAgree()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var contact = ContactTestData.ValidContact();

        contact.SetLanguages([first, second]);

        // The two exposures are the same references in different shapes — the navigation for predicates, the
        // ids for mappers. They must never disagree.
        Assert.Equal(
            contact.Languages.Select(l => l.LanguageId).OrderBy(id => id),
            contact.LanguageIds.OrderBy(id => id));
    }

    [Fact]
    public void SetJobTitle_BlankClearsIt()
    {
        var contact = ContactTestData.ValidContact();
        contact.SetJobTitle("Programme Director");

        contact.SetJobTitle("   ");

        Assert.Null(contact.JobTitle);
    }

    [Fact]
    public void SetJobTitle_TrimsValue()
    {
        var contact = ContactTestData.ValidContact();
        contact.SetJobTitle("  Programme Director  ");
        Assert.Equal("Programme Director", contact.JobTitle);
    }

    [Fact]
    public void SetLocation_ReplacesCountryAndCity()
    {
        var newCountry = Guid.NewGuid();
        var newCity = Guid.NewGuid();
        var contact = ContactTestData.ValidContact();

        contact.SetLocation(newCountry, newCity);

        Assert.Equal(newCountry, contact.CountryId);
        Assert.Equal(newCity, contact.CityId);
    }

    // The common case: a full-replace update editing a contact that already has a city, removing just the
    // city. SetLocation assigns unconditionally, so this is the transition a user actually drives — unlike
    // A_country_on_its_own_is_legal, which starts from nothing and so never exercises a clear.
    [Fact]
    public void SetLocation_ClearingTheCity_KeepsTheCountry()
    {
        var contact = ContactTestData.ValidContact();
        Assert.NotNull(contact.CityId); // ValidContact starts with both set

        contact.SetLocation(ContactTestData.DefaultCountryId, null);

        Assert.Equal(ContactTestData.DefaultCountryId, contact.CountryId);
        Assert.Null(contact.CityId);
    }

    [Fact]
    public void SetLocation_ClearingBoth_LeavesNeitherSet()
    {
        var contact = ContactTestData.ValidContact();

        contact.SetLocation(null, null);

        Assert.Null(contact.CountryId);
        Assert.Null(contact.CityId);
    }

    [Fact]
    public void SetLocation_EmptyCountryId_Rejected()
    {
        var contact = ContactTestData.ValidContact();
        Assert.ThrowsAny<ArgumentException>(() => contact.SetLocation(Guid.Empty, Guid.NewGuid()));
    }

    [Fact]
    public void SetLocation_EmptyCityId_Rejected()
    {
        var contact = ContactTestData.ValidContact();
        Assert.ThrowsAny<ArgumentException>(() => contact.SetLocation(Guid.NewGuid(), Guid.Empty));
    }

    [Fact]
    public void SetContactType_Replaces()
    {
        var contact = ContactTestData.ValidContact();
        contact.SetContactType(ContactType.Finance);
        Assert.Equal(ContactType.Finance, contact.ContactType);
    }

    [Fact]
    public void LinkToPartner_LinksAndUnlinks()
    {
        var partnerId = Guid.NewGuid();
        var contact = ContactTestData.ValidContact();

        contact.LinkToPartner(partnerId, DateTimeOffset.UtcNow);
        Assert.Equal(partnerId, contact.PartnerId);

        contact.LinkToPartner(null, DateTimeOffset.UtcNow);
        Assert.Null(contact.PartnerId);
    }

    [Fact]
    public void SetAdditionalEmails_ReplacesInFull_AndDeduplicates()
    {
        var contact = ContactTestData.ValidContact();
        var one = EmailAddress.Create("ops@acme.org");
        var two = EmailAddress.Create("finance@acme.org");

        contact.SetAdditionalEmails([one, two, one]);

        Assert.Equal(2, contact.AdditionalEmails.Count);

        contact.SetAdditionalEmails(null);
        Assert.Empty(contact.AdditionalEmails);
    }

    [Fact]
    public void SetAdditionalPhones_ReplacesInFull()
    {
        var contact = ContactTestData.ValidContact();

        contact.SetAdditionalPhones([PhoneNumber.Create("+254722222222")]);
        Assert.Single(contact.AdditionalPhones);

        contact.SetAdditionalPhones(null);
        Assert.Empty(contact.AdditionalPhones);
    }

    [Fact]
    public void Rename_TrimsAndReplaces()
    {
        var contact = ContactTestData.ValidContact();
        contact.Rename("  Fatima Ali  ");
        Assert.Equal("Fatima Ali", contact.Name);
    }

    [Fact]
    public void Rename_BlankRejected()
    {
        var contact = ContactTestData.ValidContact();
        Assert.ThrowsAny<ArgumentException>(() => contact.Rename("  "));
    }
}
