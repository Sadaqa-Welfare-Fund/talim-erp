using Ardalis.SmartEnum;
using Talim.Erp.SharedKernel.Catalogues;

namespace Talim.Erp.Srm.Domain.Partners.Enums;

public sealed class PartnerStatus : SmartEnum<PartnerStatus>, ICatalogue
{
    public static readonly PartnerStatus Draft = new(nameof(Draft), "Draft", 1);
    public static readonly PartnerStatus Active = new(nameof(Active), "Active", 2);
    public static readonly PartnerStatus Suspended = new(nameof(Suspended), "Suspended", 3);
    public static readonly PartnerStatus Archived = new(nameof(Archived), "Archived", 4);

    private PartnerStatus(string name, string displayName, int value) : base(name, value)
    {
        DisplayName = displayName;
    }

    public string Id => Name;

    public string DisplayName { get; }
}
