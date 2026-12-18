using Ardalis.Specification;
using Talim.Erp.Srm.Domain.Contacts.Enums;
using Talim.Erp.Srm.Domain.Contacts.Specifications;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;

namespace Talim.Erp.Srm.Domain.UnitTests;

// The two catalogue filters combine their ids differently, and the difference is not a preference — it is the
// cardinality of the reference. Languages are many, so their ids AND (who speaks both). A country is one, so
// its ids OR (who is in either); ANDing a scalar column is unsatisfiable and would empty every multi-value
// page. These pin both semantics, which is what makes the asymmetry a decision rather than an accident.
//
// Evaluated in memory: this proves the filter's meaning, not its SQL translation. Translation needs an EF
// configuration and a real database, and is covered when the repository lands.
public class ContactsListSpecificationTests
{
    private static readonly Guid Kenya = Guid.NewGuid();
    private static readonly Guid Somalia = Guid.NewGuid();
    private static readonly Guid Yemen = Guid.NewGuid();

    private static readonly Guid Swahili = Guid.NewGuid();
    private static readonly Guid Arabic = Guid.NewGuid();
    private static readonly Guid English = Guid.NewGuid();

    private static ContactAggregate Contact(
        string name,
        Guid countryId,
        Guid[]? languageIds = null,
        bool isActive = true,
        ContactType? type = null,
        Guid? partnerId = null)
    {
        var contact = ContactAggregate.Create(
            name,
            ContactTestData.DefaultNow,
            ContactTestData.ValidEmail(),
            ContactTestData.ValidPhone());
        contact.SetLocation(countryId, ContactTestData.DefaultCityId);

        contact.SetContactType(type ?? ContactType.Primary);

        if (!isActive)
        {
            contact.Deactivate(DateTimeOffset.UtcNow);
        }

        if (languageIds is not null)
        {
            contact.SetLanguages(languageIds);
        }

        if (partnerId is not null)
        {
            contact.LinkToPartner(partnerId, DateTimeOffset.UtcNow);
        }

        return contact;
    }

    private static List<ContactAggregate> Apply(ContactsListSpecification spec, params ContactAggregate[] source) =>
        spec.Evaluate(source).ToList();

    private static ContactsListSpecification Spec(
        string? search = null,
        bool? isActive = null,
        ContactType? contactType = null,
        Guid[]? countryIds = null,
        Guid[]? languageIds = null,
        Guid? partnerId = null,
        int pageNumber = 1,
        int pageSize = 50) =>
        new(search, isActive, contactType, countryIds, languageIds, partnerId, pageNumber, pageSize);

    [Fact]
    public void LanguageFilter_TwoIds_ReturnsOnlyContactsReferencingBoth()
    {
        var both = Contact("Both", Kenya, [Swahili, Arabic]);
        var onlyOne = Contact("OnlyOne", Kenya, [Swahili]);
        var neither = Contact("Neither", Kenya, [English]);

        var result = Apply(Spec(languageIds: [Swahili, Arabic]), both, onlyOne, neither);

        // Every id added narrows: asking for two languages asks for a contact who speaks both.
        Assert.Equal("Both", Assert.Single(result).Name);
    }

    [Fact]
    public void LanguageFilter_SingleId_ReturnsEveryContactReferencingIt()
    {
        var a = Contact("A", Kenya, [Swahili, Arabic]);
        var b = Contact("B", Somalia, [Swahili]);
        var c = Contact("C", Yemen, [English]);

        var result = Apply(Spec(languageIds: [Swahili]), a, b, c);

        Assert.Equal(2, result.Count);
        Assert.DoesNotContain(result, x => x.Name == "C");
    }

    [Fact]
    public void CountryFilter_TwoIds_ReturnsContactsFromEither()
    {
        var kenyan = Contact("Kenyan", Kenya);
        var somali = Contact("Somali", Somalia);
        var yemeni = Contact("Yemeni", Yemen);

        var result = Apply(Spec(countryIds: [Kenya, Somalia]), kenyan, somali, yemeni);

        // Membership, not conjunction — the opposite of the partner country filter, and for a reason: a
        // contact is in exactly one country.
        Assert.Equal(2, result.Count);
        Assert.DoesNotContain(result, x => x.Name == "Yemeni");
    }

    [Fact]
    public void CountryFilter_MultiValue_IsNeverTriviallyEmpty()
    {
        var kenyan = Contact("Kenyan", Kenya);
        var somali = Contact("Somali", Somalia);

        var result = Apply(Spec(countryIds: [Kenya, Somalia]), kenyan, somali);

        // An AND over a scalar column would make this empty for every multi-value request, which would read
        // as a bug rather than as an answer.
        Assert.NotEmpty(result);
    }

    // A contact with no country is in no country, so a country-filtered page must not surface it — the
    // semantics ContactsListSpecification.cs documents at the c.CountryId != null guard. The Contact() helper
    // above always calls SetLocation, so this builds the aggregate directly to reach a real null.
    [Fact]
    public void CountryFilter_ExcludesAContactWithNoCountry()
    {
        var noLocation = ContactAggregate.Create(
            "NoLocation", ContactTestData.DefaultNow, ContactTestData.ValidEmail(), ContactTestData.ValidPhone());
        var kenyan = Contact("Kenyan", Kenya);

        var result = Apply(Spec(countryIds: [Kenya]), noLocation, kenyan);

        Assert.DoesNotContain(result, c => c.Name == "NoLocation");
        Assert.Contains(result, c => c.Name == "Kenyan");
    }

    [Fact]
    public void CountryAndLanguageFilters_Combine()
    {
        var match = Contact("Match", Kenya, [Swahili, Arabic]);
        var wrongCountry = Contact("WrongCountry", Yemen, [Swahili, Arabic]);
        var wrongLanguages = Contact("WrongLanguages", Kenya, [Swahili]);

        var result = Apply(
            Spec(countryIds: [Kenya, Somalia], languageIds: [Swahili, Arabic]),
            match,
            wrongCountry,
            wrongLanguages);

        Assert.Equal("Match", Assert.Single(result).Name);
    }

    [Fact]
    public void EmptyId_DroppedFromLanguageFilter()
    {
        var speaker = Contact("Speaker", Kenya, [Swahili]);

        var result = Apply(Spec(languageIds: [Swahili, Guid.Empty]), speaker);

        // A filter is a question, not a write: an empty id is dropped rather than rejected.
        Assert.Single(result);
    }

    [Fact]
    public void EmptyId_DroppedFromCountryFilter()
    {
        var kenyan = Contact("Kenyan", Kenya);

        var result = Apply(Spec(countryIds: [Kenya, Guid.Empty]), kenyan);

        Assert.Single(result);
    }

    [Fact]
    public void Search_IsCaseInsensitive()
    {
        var amina = Contact("Amina Yusuf", Kenya);
        var other = Contact("Bilal Omar", Kenya);

        var result = Apply(Spec(search: "AMINA"), amina, other);

        Assert.Equal("Amina Yusuf", Assert.Single(result).Name);
    }

    [Fact]
    public void IsActiveFilter_False_NarrowsToInactive()
    {
        var active = Contact("Active", Kenya);
        var inactive = Contact("Inactive", Kenya, isActive: false);

        var result = Apply(Spec(isActive: false), active, inactive);

        Assert.Equal("Inactive", Assert.Single(result).Name);
    }

    [Fact]
    public void IsActiveFilter_True_NarrowsToActive()
    {
        var active = Contact("Active", Kenya);
        var inactive = Contact("Inactive", Kenya, isActive: false);

        var result = Apply(Spec(isActive: true), active, inactive);

        Assert.Equal("Active", Assert.Single(result).Name);
    }

    [Fact]
    public void ContactTypeFilter_NarrowsToThatType()
    {
        var primary = Contact("Primary", Kenya);
        var finance = Contact("Finance", Kenya, type: ContactType.Finance);

        var result = Apply(Spec(contactType: ContactType.Finance), primary, finance);

        Assert.Equal("Finance", Assert.Single(result).Name);
    }

    [Fact]
    public void PartnerFilter_NarrowsToThatPartner()
    {
        var partnerId = Guid.NewGuid();
        var linked = Contact("Linked", Kenya, partnerId: partnerId);
        var unlinked = Contact("Unlinked", Kenya);
        var otherPartner = Contact("Other", Kenya, partnerId: Guid.NewGuid());

        var result = Apply(Spec(partnerId: partnerId), linked, unlinked, otherPartner);

        Assert.Equal("Linked", Assert.Single(result).Name);
    }

    [Fact]
    public void NoFilters_NarrowsNothing()
    {
        var a = Contact("A", Kenya, [Swahili]);
        var b = Contact("B", Yemen, isActive: false, type: ContactType.Finance);

        var result = Apply(Spec(), a, b);

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public void Results_AreOrderedByName()
    {
        var result = Apply(
            Spec(),
            Contact("Charlie", Kenya),
            Contact("Alice", Kenya),
            Contact("Bob", Kenya));

        Assert.Equal(["Alice", "Bob", "Charlie"], result.Select(c => c.Name));
    }

    [Fact]
    public void PageWindow_IsApplied()
    {
        var result = Apply(
            Spec(pageNumber: 2, pageSize: 2),
            Contact("Alice", Kenya),
            Contact("Bob", Kenya),
            Contact("Charlie", Kenya),
            Contact("Dana", Kenya));

        Assert.Equal(["Charlie", "Dana"], result.Select(c => c.Name));
    }
}
