using Talim.Erp.SharedKernel.ValueObjects;
using Talim.Erp.Srm.Application.Features.Partners.Mappers;
using Talim.Erp.Srm.Domain.Contacts.Enums;
using Talim.Erp.Srm.Domain.Partners.Enums;
using Talim.Erp.Srm.Domain.Partners.ValueObjects;
using ContactAggregate = Talim.Erp.Srm.Domain.Contacts.Aggregates.Contact;
using PartnerAggregate = Talim.Erp.Srm.Domain.Partners.Aggregates.Partner;

namespace Talim.Erp.Srm.Application.UnitTests;

// A partner response used to name its primary contact by bare id, so anything rendering a partner had to fetch
// the contact separately — the one reference in the payload a client could not resolve from the response alone.
// These pin the projection: the object when there is a contact, null when there is not, and the id appearing
// once rather than beside a duplicate field.
public sealed class PartnerPrimaryContactProjectionTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Kenya = Guid.NewGuid();
    private static readonly Guid Nairobi = Guid.NewGuid();
    private static readonly Guid Australia = Guid.NewGuid();
    private static readonly Guid Sydney = Guid.NewGuid();
    private static readonly Guid Ngo = Guid.NewGuid();

    private static PartnerCatalogueNames Names() => PartnerCatalogueNames.From(
    [
        (Australia, "Australia"),
        (Sydney, "Sydney"),
        (Kenya, "Kenya"),
        (Nairobi, "Nairobi"),
        (Ngo, "NGO"),
    ]);

    private static PartnerAggregate BuildPartner() => PartnerAggregate.Create(
        "Acme Relief", Now, Ngo,
        EmailAddress.Create("hi@acme.org"),
        PhoneNumber.Create("+61400000000"),
        Address.Create("1 King St", null, Sydney, null, "2000", Australia));

    private static ContactAggregate BuildContact()
    {
        var contact = ContactAggregate.Create(
            "Amina Yusuf", Now,
            EmailAddress.Create("amina@acme.org"),
            PhoneNumber.Create("+254700000000"));
        contact.SetLocation(Kenya, Nairobi);
        contact.SetContactType(ContactType.Primary);
        contact.SetChannels(
            EmailAddress.Create("amina@acme.org"), PhoneNumber.Create("+254700000000"), null, null,
            ContactChannel.Email);
        contact.SetJobTitle("Programme Lead");
        return contact;
    }

    [Fact]
    public void PartnerWithPrimaryContact_ProjectsTheWholeContact()
    {
        var partner = BuildPartner();
        var contact = BuildContact();
        contact.LinkToPartner(partner.Id, Now);
        contact.MarkPrimaryFor(partner.Id, Now);

        var dto = PartnerMappers.ToDto(partner, Names().WithPrimaryContact(contact));

        Assert.NotNull(dto.PrimaryContact);
        Assert.Equal(contact.Id, dto.PrimaryContact!.Id);
        Assert.Equal("Amina Yusuf", dto.PrimaryContact.Name);
        Assert.Equal("Programme Lead", dto.PrimaryContact.JobTitle);
        Assert.Equal("amina@acme.org", dto.PrimaryContact.Email);
        Assert.Equal("+254700000000", dto.PrimaryContact.Phone);
    }

    // The contact's country rides the partner's own country lookup — if that union were dropped the name would
    // fall back to the raw id, which is what this asserts against.
    [Fact]
    public void TheContactsCountryIsResolvedByName()
    {
        var partner = BuildPartner();
        var contact = BuildContact();
        contact.LinkToPartner(partner.Id, Now);
        contact.MarkPrimaryFor(partner.Id, Now);

        var dto = PartnerMappers.ToDto(partner, Names().WithPrimaryContact(contact));

        Assert.NotNull(dto.PrimaryContact!.Country);
        Assert.Equal(Kenya.ToString(), dto.PrimaryContact.Country.Id);
        Assert.Equal("Kenya", dto.PrimaryContact.Country.Name);
    }

    [Fact]
    public void SmartEnumChannelsProjectWithoutAResolvedName()
    {
        var partner = BuildPartner();
        var contact = BuildContact();
        contact.LinkToPartner(partner.Id, Now);
        contact.MarkPrimaryFor(partner.Id, Now);

        var dto = PartnerMappers.ToDto(partner, Names().WithPrimaryContact(contact));

        var primaryContact = dto.PrimaryContact;
        Assert.NotNull(primaryContact);
        var contactType = primaryContact.ContactType;
        var preferredChannel = primaryContact.PreferredChannel;
        Assert.NotNull(contactType);
        Assert.NotNull(preferredChannel);
        Assert.Equal(ContactType.Primary.Name, contactType.Id);

        var contactPreferredChannel = contact.PreferredChannel;
        Assert.NotNull(contactPreferredChannel);
        Assert.Equal(contactPreferredChannel.Name, preferredChannel.Id);
    }

    [Fact]
    public void PartnerWithoutPrimaryContact_ProjectsNull()
    {
        var dto = PartnerMappers.ToDto(BuildPartner(), Names());

        Assert.Null(dto.PrimaryContact);
    }

    // The id lives on the object and nowhere else: the write endpoint takes it back from there, which is why
    // no parallel field survives.
    [Fact]
    public void TheResponseCarriesTheContactOnceAndRoundTripsItsId()
    {
        var partner = BuildPartner();
        var contact = BuildContact();
        contact.LinkToPartner(partner.Id, Now);
        contact.MarkPrimaryFor(partner.Id, Now);

        var response = PartnerMappers.ToResponse(PartnerMappers.ToDto(partner, Names().WithPrimaryContact(contact)));

        Assert.NotNull(response.PrimaryContact);
        Assert.Equal(contact.Id, response.PrimaryContact!.Id);
        Assert.NotNull(response.PrimaryContact.Country);
        Assert.Equal("Kenya", response.PrimaryContact.Country.Name);
        Assert.Equal(contact.PrimaryForPartnerId, partner.Id);
    }

    [Fact]
    public void ResponseWithoutPrimaryContact_IsNull()
    {
        var response = PartnerMappers.ToResponse(PartnerMappers.ToDto(BuildPartner(), Names()));

        Assert.Null(response.PrimaryContact);
    }
}
