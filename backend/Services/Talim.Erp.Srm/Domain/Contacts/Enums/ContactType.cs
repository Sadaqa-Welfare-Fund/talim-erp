using Ardalis.SmartEnum;
using Talim.Erp.SharedKernel.Catalogues;

namespace Talim.Erp.Srm.Domain.Contacts.Enums;

/// <summary>What a contact is to us — the hat they wear, not the person. A closed set defined in code and
/// exposed through the catalogue directory, unlike Country and Language, which are editable catalogue
/// aggregates with rows of their own.</summary>
public sealed class ContactType : SmartEnum<ContactType>, ICatalogue
{
    public static readonly ContactType Primary = new(nameof(Primary), "Primary", 1);
    public static readonly ContactType Finance = new(nameof(Finance), "Finance", 2);
    public static readonly ContactType Technical = new(nameof(Technical), "Technical", 3);
    public static readonly ContactType Operations = new(nameof(Operations), "Operations", 4);
    public static readonly ContactType Emergency = new(nameof(Emergency), "Emergency", 5);
    public static readonly ContactType Other = new(nameof(Other), "Other", 99);

    private ContactType(string name, string displayName, int value) : base(name, value)
    {
        DisplayName = displayName;
    }

    public string Id => Name;

    public string DisplayName { get; }
}
