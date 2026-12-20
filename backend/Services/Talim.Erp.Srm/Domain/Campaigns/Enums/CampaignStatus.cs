using Ardalis.SmartEnum;
using Talim.Erp.SharedKernel.Catalogues;

namespace Talim.Erp.Srm.Domain.Campaigns.Enums;

/// <summary>
/// The lifecycle state of a campaign. A campaign is born Draft (or Active) and moves only through the
/// aggregate's guarded transitions. Persisted by name, never ordinal — a reordered enum must not reinterpret
/// stored rows. It is a state machine, not a label, which is why it stays a <see cref="SmartEnum{T}"/> rather
/// than a database catalogue (unlike CampaignType).
/// </summary>
public sealed class CampaignStatus : SmartEnum<CampaignStatus>, ICatalogue
{
    public static readonly CampaignStatus Draft = new(nameof(Draft), "Draft", 1);
    public static readonly CampaignStatus Planned = new(nameof(Planned), "Planned", 2);
    public static readonly CampaignStatus Active = new(nameof(Active), "Active", 3);
    public static readonly CampaignStatus Completed = new(nameof(Completed), "Completed", 4);
    public static readonly CampaignStatus Archived = new(nameof(Archived), "Archived", 5);

    private CampaignStatus(string name, string displayName, int value) : base(name, value)
    {
        DisplayName = displayName;
    }

    public string Id => Name;

    public string DisplayName { get; }
}
