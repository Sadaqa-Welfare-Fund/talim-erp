using Ardalis.SmartEnum;
using Talim.Erp.SharedKernel.Catalogues;

namespace Talim.Erp.Srm.Domain.Contacts.Enums;

/// <summary>Preferred way to reach a contact — the populated channel it points at must exist on the contact.</summary>
public sealed class ContactChannel : SmartEnum<ContactChannel>, ICatalogue
{
    public static readonly ContactChannel Phone = new(nameof(Phone), "Phone", 1);
    public static readonly ContactChannel Email = new(nameof(Email), "Email", 2);
    public static readonly ContactChannel WhatsApp = new(nameof(WhatsApp), "WhatsApp", 3);

    private ContactChannel(string name, string displayName, int value) : base(name, value)
    {
        DisplayName = displayName;
    }

    public string Id => Name;

    public string DisplayName { get; }
}
