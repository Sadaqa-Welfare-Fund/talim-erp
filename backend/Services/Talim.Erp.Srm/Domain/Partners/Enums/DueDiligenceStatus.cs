using Ardalis.SmartEnum;
using Talim.Erp.SharedKernel.Catalogues;

namespace Talim.Erp.Srm.Domain.Partners.Enums;

public sealed class DueDiligenceStatus : SmartEnum<DueDiligenceStatus>, ICatalogue
{
    public static readonly DueDiligenceStatus NotStarted = new(nameof(NotStarted), "Not Started", 1);
    public static readonly DueDiligenceStatus InProgress = new(nameof(InProgress), "In Progress", 2);
    public static readonly DueDiligenceStatus Approved = new(nameof(Approved), "Approved", 3);
    public static readonly DueDiligenceStatus Rejected = new(nameof(Rejected), "Rejected", 4);

    private DueDiligenceStatus(string name, string displayName, int value) : base(name, value)
    {
        DisplayName = displayName;
    }

    public string Id => Name;

    public string DisplayName { get; }
}
