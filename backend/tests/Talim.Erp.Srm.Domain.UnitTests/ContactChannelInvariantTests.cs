using Talim.Erp.SharedKernel.Exceptions;
using Talim.Erp.Srm.Domain.Contacts.Enums;

namespace Talim.Erp.Srm.Domain.UnitTests;

// The channel invariant lives in SetChannels, which owns the whole channel slice: a preferred channel must
// name a channel that carries a value. These cover the accepted combinations and the rejected ones — in
// particular that no call sequence can leave the preference pointing at nothing.
public class ContactChannelInvariantTests
{
    [Fact]
    public void SetChannels_WhatsAppPreferred_WithNumber_Accepted()
    {
        var contact = ContactTestData.ValidContact();

        contact.SetChannels(
            ContactTestData.ValidEmail(),
            ContactTestData.ValidPhone(),
            ContactTestData.ValidWhatsapp(),
            emergency: null,
            ContactChannel.WhatsApp);

        Assert.Equal(ContactChannel.WhatsApp, contact.PreferredChannel);
        Assert.NotNull(contact.Whatsapp);
    }

    [Fact]
    public void SetChannels_WhatsAppPreferred_WithoutNumber_Rejected()
    {
        var contact = ContactTestData.ValidContact();

        Assert.Throws<BusinessRuleViolationException>(() => contact.SetChannels(
            ContactTestData.ValidEmail(),
            ContactTestData.ValidPhone(),
            whatsapp: null,
            emergency: null,
            ContactChannel.WhatsApp));
    }

    [Fact]
    public void SetChannels_ClearingWhatsApp_CannotOrphanThePreference()
    {
        var contact = ContactTestData.ValidContact();
        contact.SetChannels(
            ContactTestData.ValidEmail(),
            ContactTestData.ValidPhone(),
            ContactTestData.ValidWhatsapp(),
            emergency: null,
            ContactChannel.WhatsApp);

        // Replacing the channel set without the number, while still preferring WhatsApp, is the exact hole
        // that separate setters would have left open.
        Assert.Throws<BusinessRuleViolationException>(() => contact.SetChannels(
            ContactTestData.ValidEmail(),
            ContactTestData.ValidPhone(),
            whatsapp: null,
            emergency: null,
            ContactChannel.WhatsApp));
    }

    [Fact]
    public void SetChannels_RejectedCall_LeavesContactUntouched()
    {
        var contact = ContactTestData.ValidContact();
        contact.SetChannels(
            ContactTestData.ValidEmail(),
            ContactTestData.ValidPhone(),
            ContactTestData.ValidWhatsapp(),
            emergency: null,
            ContactChannel.WhatsApp);

        try
        {
            contact.SetChannels(
                ContactTestData.ValidEmail(),
                ContactTestData.ValidPhone(),
                whatsapp: null,
                emergency: null,
                ContactChannel.WhatsApp);
        }
        catch (BusinessRuleViolationException)
        {
            // Expected — the point of the test is what survives it.
        }

        Assert.NotNull(contact.Whatsapp);
        Assert.Equal(ContactChannel.WhatsApp, contact.PreferredChannel);
    }

    [Fact]
    public void SetChannels_ClearingWhatsApp_AllowedWhenPreferenceMovesOff()
    {
        var contact = ContactTestData.ValidContact();
        contact.SetChannels(
            ContactTestData.ValidEmail(),
            ContactTestData.ValidPhone(),
            ContactTestData.ValidWhatsapp(),
            emergency: null,
            ContactChannel.WhatsApp);

        contact.SetChannels(
            ContactTestData.ValidEmail(),
            ContactTestData.ValidPhone(),
            whatsapp: null,
            emergency: null,
            ContactChannel.Email);

        Assert.Null(contact.Whatsapp);
        Assert.Equal(ContactChannel.Email, contact.PreferredChannel);
    }

    [Theory]
    [InlineData("Email")]
    [InlineData("Phone")]
    public void SetChannels_RequiredChannels_AlwaysSelectable(string channelName)
    {
        var contact = ContactTestData.ValidContact();
        var channel = ContactChannel.FromName(channelName);

        contact.SetChannels(
            ContactTestData.ValidEmail(),
            ContactTestData.ValidPhone(),
            whatsapp: null,
            emergency: null,
            channel);

        Assert.Equal(channel, contact.PreferredChannel);
    }

    [Fact]
    public void SetChannels_ReplacesEmergencyContact_InFull()
    {
        var contact = ContactTestData.ValidContact();

        contact.SetChannels(
            ContactTestData.ValidEmail(),
            ContactTestData.ValidPhone(),
            whatsapp: null,
            ContactTestData.ValidWhatsapp(),
            ContactChannel.Email);
        Assert.NotNull(contact.EmergencyContact);

        // An omitted optional value clears it — the full-replace contract.
        contact.SetChannels(
            ContactTestData.ValidEmail(),
            ContactTestData.ValidPhone(),
            whatsapp: null,
            emergency: null,
            ContactChannel.Email);
        Assert.Null(contact.EmergencyContact);
    }
}
