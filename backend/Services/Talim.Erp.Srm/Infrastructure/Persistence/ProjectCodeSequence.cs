namespace Talim.Erp.Srm.Infrastructure.Persistence;

/// <summary>Infra table backing the per-campaign project-code counter. Not a domain aggregate — a scoped
/// sequence advanced by an atomic upsert, never derived from <c>Projects</c> rows (so deletes never lower it).</summary>
public sealed class ProjectCodeSequence
{
    public Guid CampaignId { get; set; }
    public long NextValue { get; set; }
}
