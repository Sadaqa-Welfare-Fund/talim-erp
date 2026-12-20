using Ardalis.SmartEnum;
using Talim.Erp.SharedKernel.Catalogues;

namespace Talim.Erp.Srm.Domain.Projects.Enums;

/// <summary>The project's approval-gated lifecycle state. Born Draft; moves only through the aggregate's guarded,
/// data-carrying transitions.</summary>
public sealed class ProjectStatus : SmartEnum<ProjectStatus>, ICatalogue
{
    public static readonly ProjectStatus Draft = new(nameof(Draft), "Draft", 1);
    public static readonly ProjectStatus Proposal = new(nameof(Proposal), "Proposal", 2);
    public static readonly ProjectStatus Planned = new(nameof(Planned), "Planned", 3);
    public static readonly ProjectStatus InProgress = new(nameof(InProgress), "In Progress", 4);
    public static readonly ProjectStatus Completed = new(nameof(Completed), "Completed", 5);
    public static readonly ProjectStatus Rejected = new(nameof(Rejected), "Rejected", 6);
    public static readonly ProjectStatus Cancelled = new(nameof(Cancelled), "Cancelled", 7);

    private ProjectStatus(string name, string displayName, int value) : base(name, value) => DisplayName = displayName;

    public string Id => Name;
    public string DisplayName { get; }
}
