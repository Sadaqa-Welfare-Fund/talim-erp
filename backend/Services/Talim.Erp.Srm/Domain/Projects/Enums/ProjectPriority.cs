using Ardalis.SmartEnum;
using Talim.Erp.SharedKernel.Catalogues;

namespace Talim.Erp.Srm.Domain.Projects.Enums;

/// <summary>An ordered priority scale (Low &lt; Medium &lt; High &lt; Urgent) — the RiskLevel shape.</summary>
public sealed class ProjectPriority : SmartEnum<ProjectPriority>, ICatalogue
{
    public static readonly ProjectPriority Low = new(nameof(Low), "Low", 1);
    public static readonly ProjectPriority Medium = new(nameof(Medium), "Medium", 2);
    public static readonly ProjectPriority High = new(nameof(High), "High", 3);
    public static readonly ProjectPriority Urgent = new(nameof(Urgent), "Urgent", 4);

    private ProjectPriority(string name, string displayName, int value) : base(name, value) => DisplayName = displayName;

    public string Id => Name;
    public string DisplayName { get; }
}
